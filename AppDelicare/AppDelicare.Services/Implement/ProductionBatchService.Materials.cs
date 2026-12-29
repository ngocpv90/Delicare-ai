using System.Globalization;
using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.56 (D-154): tab "Nguyên liệu &amp; xuất kho" của mẻ – Cần và Đã xuất cùng quy về <b>đơn vị kho</b> của nguyên liệu (quy đổi UI-6.22 / D-103),
    /// lô theo dòng (dòng phiếu Đã xuất + thẻ quét tem LOT-TAG-1), phiếu xuất của mẻ (liên kết qua Note – GAP-PRD-04), chi phí (quyền Giá vốn),
    /// "Xuất phần còn thiếu" = mỗi kho 1 phiếu Nháp, FEFO tự phân bổ, không tự ghi sổ.
    /// </summary>
    public partial class ProductionBatchService
    {
        private static readonly Dictionary<string, (int Order, string Name)> MaterialStates = new()
        {
            ["short"] = (0, "Thiếu"), ["none"] = (1, "Chưa xuất"), ["unit"] = (2, "Thiếu quy đổi đơn vị"), ["draft"] = (3, "Phiếu nháp"),
            ["dev"] = (4, "Lệch FEFO"), ["over"] = (5, "Dư"), ["ok"] = (6, "Đủ"),
        };

        private static string StorageName(string? t) => (t ?? string.Empty).ToUpperInvariant() switch
        {
            "CHILLED" or "COOL" or "MAT" => "Mát",
            "FROZEN" or "DONG" => "Đông",
            "" => string.Empty,
            _ => "Khô",
        };

        public async Task<IResult<BatchMaterialBoardModel>> GetMaterialBoard(Guid id)
        {
            try
            {
                var board = await MaterialBoardAsync(id);
                return board == null ? Result<BatchMaterialBoardModel>.Fail(ConstantHelper.Message.BatchNotFound)
                    : Result<BatchMaterialBoardModel>.Success(board, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMaterialBoard: ", ex.ToString()));
                throw;
            }
        }

        private async Task<BatchMaterialBoardModel?> MaterialBoardAsync(Guid id)
        {
            var db = _unitOfWork.DbContext;
            var batch = await db.ProductionBatch.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted);
            var order = batch == null ? null : await db.ProductionOrder.AsNoTracking().FirstOrDefaultAsync(o => o.Id == batch.ProductionOrderId);
            if (batch == null || order == null)
            {
                return null;
            }
            DateTime today = _clock.Today;
            decimal tol = _rules.MaterialIssueTolerancePercent < 0 ? 0 : _rules.MaterialIssueTolerancePercent;
            var materials = await ProductionRules.MaterialsAsync(db, order, batch, _rules);
            var issues = await ProductionRules.IssuesOf(db, batch).Where(i => i.Status != MaterialIssueStatus.Cancelled).OrderBy(i => i.CreatedDate).ToListAsync();
            var issueIds = issues.Select(i => i.Id).ToList();
            // KBEP-1: phiếu xuất ca của lệnh tính cho mẻ theo tỷ lệ suất (ProductionRules.IssueSharesAsync) – cùng số với Kho (WarehouseToday/GetKitchenOut).
            var shares = await ProductionRules.IssueSharesAsync(db, batch, issues);
            var issueLines = await db.MaterialIssueLine.AsNoTracking().Where(l => issueIds.Contains(l.MaterialIssueId) && !l.IsDeleted).ToListAsync();
            var ingredientIds = materials.Select(m => m.IngredientId).Distinct().ToList();
            var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var unitRows = await db.UnitMeasure.AsNoTracking().ToListAsync();
            var units = unitRows.ToDictionary(u => u.Id);
            var warehouseIds = issues.Select(i => i.WarehouseId).Distinct().ToList();
            var lotIds = issueLines.Select(l => l.MaterialLotId ?? l.LotId).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
            var lots = await db.MaterialLot.AsNoTracking().Where(l => lotIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
            var supplierIds = lots.Values.Select(l => l.SupplierId).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
            var suppliers = await db.Supplier.AsNoTracking().Where(s => supplierIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
            // Kho mặc định của nguyên liệu chưa xuất: kho có tồn khả dụng nhiều nhất (đã giữ chỗ hết cho các mẻ → kho có tồn thực nhiều nhất).
            var stockWarehouse = await db.InventoryBalance.AsNoTracking()
                .Where(b => !b.IsDeleted && ingredientIds.Contains(b.IngredientId) && b.OnHandQuantity > 0)
                .GroupBy(b => new { b.IngredientId, b.WarehouseId }).Select(g => new { g.Key.IngredientId, g.Key.WarehouseId, Available = g.Sum(x => x.AvailableQuantity), OnHand = g.Sum(x => x.OnHandQuantity) })
                .ToListAsync();
            var bestWarehouse = stockWarehouse.GroupBy(x => x.IngredientId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Available).ThenByDescending(x => x.OnHand).First().WarehouseId);
            warehouseIds = [.. warehouseIds.Concat(bestWarehouse.Values).Distinct()];
            var warehouses = await db.Warehouse.AsNoTracking().Where(w => warehouseIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name ?? w.Code);
            var issueById = issues.ToDictionary(i => i.Id);
            var userIds = issues.Where(i => i.Status == MaterialIssueStatus.Issued).Select(i => i.ModifiedBy ?? i.CreatedBy).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
            var users = await db.User.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName);
            var recipe = await db.Recipe.AsNoTracking().FirstOrDefaultAsync(r => r.Id == order.RecipeId);

            var board = new BatchMaterialBoardModel
            {
                BatchId = batch.Id, BatchNumber = Number(batch), BatchStatus = batch.Status,
                PlannedPortions = batch.PlannedQuantity ?? batch.PlannedQty ?? 0m,
                RecipeVersion = recipe == null ? null : recipe.VersionCode ?? "v" + recipe.VersionNo.ToString(CultureInfo.InvariantCulture),
                PlannedStart = batch.StartTime ?? batch.StartDate,
                CanIssue = batch.Status is ProductionBatchStatus.Planned or ProductionBatchStatus.Cooking,
                TolerancePercent = tol,
            };
            // SCB-2.3 (D-164 e): kho bảo quản đã cấp cho mẻ (ISSUE / KitchenSupply) tính vào "đã xuất" – cùng mã: đúng số; thành phẩm cùng mã gốc: số ÷ hệ số chín.
            var kSupply = await db.InventoryTransaction.AsNoTracking()
                .Where(t => !t.IsDeleted && t.ReferenceType == InventoryReferenceType.KitchenSupply && t.ReferenceId == batch.Id)
                .Select(t => new { t.IngredientId, t.QuantityOut, t.UnitId }).ToListAsync();
            var kIds = kSupply.Select(k => k.IngredientId).Distinct().ToList();
            var kIng = await db.Ingredient.AsNoTracking().Where(i => kIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => new { i.ProcessState, i.SourceIngredientId });
            var kUsed = new HashSet<int>();
            foreach (var group in materials.GroupBy(m => m.IngredientId))
            {
                var ing = ingredients.GetValueOrDefault(group.Key);
                var mine = issueLines.Where(l => l.IngredientId == group.Key).ToList();
                Guid? warehouse = mine.Select(l => (Guid?)issueById[l.MaterialIssueId].WarehouseId).FirstOrDefault() ?? (bestWarehouse.TryGetValue(group.Key, out var bw) ? bw : null);
                Guid? unit = ing == null ? null : warehouse is { } wh ? await ProductionRules.StockUnitAsync(db, wh, ing)
                    : (ing.BaseUnitId is { } b && b != Guid.Empty ? b : ing.BaseUomId is { } o && o != Guid.Empty ? o : null);
                unit ??= group.First().RecipeUnitId;
                bool missing = false;
                decimal required = 0;
                foreach (var m in group)
                {
                    decimal? q = await ProductionRules.ToUnitAsync(_uomConversionService, m.RequiredQuantity, m.RecipeUnitId, unit.Value, today);
                    if (q == null) { missing = true; } else { required += q.Value; }
                }
                decimal issued = 0, draft = 0;
                var lotRows = new List<BatchMaterialLotModel>();
                foreach (var l in mine)
                {
                    var issue = issueById[l.MaterialIssueId];
                    Guid from = l.UnitId != Guid.Empty ? l.UnitId : l.UomId != Guid.Empty ? l.UomId : unit.Value;
                    decimal? q = await ProductionRules.ToUnitAsync(_uomConversionService, l.Quantity * shares.GetValueOrDefault(issue.Id, 1m), from, unit.Value, today);
                    if (q == null)
                    {
                        missing = true;
                        continue;
                    }
                    if (issue.Status == MaterialIssueStatus.Issued)
                    {
                        issued += q.Value;
                        Guid? lotId = l.MaterialLotId ?? l.LotId;
                        var lot = lotId != null ? lots.GetValueOrDefault(lotId.Value) : null;
                        string? dev = LotScanTags.Deviation(l);
                        lotRows.Add(new BatchMaterialLotModel
                        {
                            MaterialLotId = lotId, LotNumber = lot?.LotNumber ?? lot?.LotNo, SupplierName = lot?.SupplierId != null ? suppliers.GetValueOrDefault(lot.SupplierId.Value) : null,
                            ReceivedDate = lot?.ReceivedDate, ExpiryDate = lot?.ExpiryDate, Quantity = ProductionRules.Round4(q.Value),
                            IssueId = issue.Id, IssueNumber = issue.IssueNumber ?? issue.IssueNo,
                            Scan = dev != null ? "dev" : LotScanTags.IsConfirmed(l) ? "ok" : "none", ScanReason = dev,
                        });
                    }
                    else
                    {
                        draft += q.Value;
                    }
                }
                for (int k = 0; k < kSupply.Count; k++)
                {
                    var t = kSupply[k];
                    if (kUsed.Contains(k)) continue;
                    bool same = t.IngredientId == group.Key;
                    bool cookedOfRoot = !same && kIng.TryGetValue(t.IngredientId, out var ki) && ki.ProcessState == "COOKED" && ki.SourceIngredientId != null
                                        && ki.SourceIngredientId == (ing?.SourceIngredientId ?? group.Key);
                    if (!same && !cookedOfRoot) continue;
                    decimal? q = await ProductionRules.ToUnitAsync(_uomConversionService, t.QuantityOut, t.UnitId, unit.Value, today);
                    if (q == null) continue;
                    decimal ratio = same ? 1m
                        : (await KitchenYieldRules.RatiosAsync(db, [group.Key], _clock.Now, _rules.Waste.AvgDays, _rules.KitchenStore.DefaultYieldRatio))[group.Key];
                    issued += q.Value / (ratio <= 0 ? 1m : ratio);
                    kUsed.Add(k);
                }
                var u = units.GetValueOrDefault(unit.Value);
                bool count = u?.DecimalPrecision == 0;
                // KBEP-1: dòng có phiếu xuất ca chia cho nhiều mẻ – đơn vị đếm hiện số nguyên, lệch dưới 1 đơn vị do chia không coi là thiếu.
                bool sharedLine = mine.Any(l => issueById[l.MaterialIssueId].IssueKind == MaterialIssueKind.Shift && shares.GetValueOrDefault(l.MaterialIssueId, 1m) < 1m);
                if (count)
                {
                    required = Math.Ceiling(required);
                    if (sharedLine)
                    {
                        issued = Math.Round(issued, 0, MidpointRounding.AwayFromZero);
                        draft = Math.Round(draft, 0, MidpointRounding.AwayFromZero);
                    }
                }
                var draftIssue = mine.Select(l => issueById[l.MaterialIssueId]).FirstOrDefault(i => i.Status == MaterialIssueStatus.Draft);
                var first = group.First();
                var line = new BatchMaterialLineModel
                {
                    IngredientId = group.Key, IngredientCode = ing?.Code, IngredientName = ing?.Name ?? first.IngredientName,
                    StorageType = ing?.StorageType, StorageName = StorageName(ing?.StorageType),
                    QuantityPerServing = group.Sum(m => m.QuantityPerServing), RecipeUnitName = first.RecipeUnitName,
                    WarehouseId = warehouse, WarehouseName = warehouse != null ? warehouses.GetValueOrDefault(warehouse.Value) : null,
                    UnitId = unit, UnitName = u?.Name ?? u?.Code, IsCountUnit = count,
                    Required = ProductionRules.Round4(required), Issued = ProductionRules.Round4(issued), Draft = ProductionRules.Round4(draft),
                    Difference = ProductionRules.Round4(issued - required), Shortage = ProductionRules.Round4(Math.Max(0, required - issued)),
                    DraftIssueId = draftIssue?.Id, DraftIssueNumber = draftIssue?.IssueNumber ?? draftIssue?.IssueNo,
                    ListLot = lotRows,
                };
                decimal tolQty = count ? (sharedLine ? 1m : 0m) : required * tol / 100m;
                line.Status = missing ? "unit"
                    : issued <= 0 ? (draft > 0 ? "draft" : "none")
                    : issued < required - tolQty ? (draft > 0 ? "draft" : "short")
                    : !count && issued > required + tolQty ? "over"
                    : lotRows.Any(l => l.Scan == "dev") ? "dev" : "ok";
                if (missing)
                {
                    line.Message = $"Thiếu quy đổi đơn vị {first.RecipeUnitName} → {line.UnitName} – khai báo ở Đơn vị tính";
                }
                (line.SortOrder, line.StatusName) = MaterialStates[line.Status];
                if (line.Status == "none" && warehouse != null && required > 0)
                {
                    // Lô FEFO đầu tiên còn tồn thực, không bị chặn (hết hạn / QC không đạt / tạm giữ) – tồn đã giữ chỗ cho chính các mẻ của lệnh vẫn tính.
                    bool fefo = await InventoryLotRules.UseFefoAsync(db, warehouse.Value, group.Key);
                    var rows = await InventoryLotRules.LoadAsync(db, today, _rules.ExpiringLotDays, warehouse.Value, group.Key, prepFull: _rules.Prep.IsFull, fullSince: _rules.Prep.FullSince, issueRules: _rules.Issue);
                    var pick = InventoryLotRules.OrderForPick(rows.Where(r => r.BlockReason == null && r.MaterialLotId != null && r.OnHandQuantity > 0), fefo).FirstOrDefault();
                    if (pick != null)
                    {
                        line.SuggestedLot = $"{pick.LotNumber} · HSD {pick.ExpiryDate:dd/MM/yyyy} · còn {pick.OnHandQuantity.ToString("0.##", CultureInfo.InvariantCulture)} {line.UnitName}";
                    }
                }
                board.ListLine.Add(line);
            }
            board.ListLine = [.. board.ListLine.OrderBy(l => l.SortOrder).ThenBy(l => l.IngredientName)];
            var L = board.ListLine;
            board.CountTotal = L.Count;
            board.CountShort = L.Count(l => l.Status == "short");
            board.CountNone = L.Count(l => l.Status == "none");
            board.CountDraft = L.Count(l => l.Status == "draft");
            board.CountDeviation = L.Count(l => l.Status == "dev");
            board.CountOver = L.Count(l => l.Status == "over");
            board.CountOk = L.Count(l => l.Status == "ok");
            board.CountUnitMissing = L.Count(l => l.Status == "unit");
            board.CountReceived = board.CountOk + board.CountDeviation + board.CountOver;
            board.LotsConfirmed = L.Sum(l => l.ListLot.Count(x => x.Scan == "ok"));
            board.WarehouseCount = L.Where(l => l.WarehouseId != null).Select(l => l.WarehouseId).Distinct().Count();
            board.ListIssue = [.. issues.Select(i => new BatchMaterialIssueModel
            {
                Id = i.Id, IssueNumber = i.IssueNumber ?? i.IssueNo, Status = i.Status, StatusName = MaterialIssueStatus.Label(i.Status),
                WarehouseId = i.WarehouseId, WarehouseName = warehouses.GetValueOrDefault(i.WarehouseId),
                LineCount = issueLines.Count(l => l.MaterialIssueId == i.Id),
                IssuedBy = i.Status == MaterialIssueStatus.Issued && (i.ModifiedBy ?? i.CreatedBy) is { } by ? users.GetValueOrDefault(by) : null,
                At = i.ModifiedDate ?? i.CreatedDate,
            })];
            return board;
        }

        /// <summary>D-154 h: chi phí nguyên liệu – đã xuất = Σ số xuất × đơn giá lô; theo suất; định mức = giá thành chuẩn × suất kế hoạch; chưa xuất → dự kiến.</summary>
        public async Task<IResult<BatchMaterialCostModel>> GetMaterialCost(Guid id)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var batch = await db.ProductionBatch.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted);
                if (batch == null)
                {
                    return Result<BatchMaterialCostModel>.Fail(ConstantHelper.Message.BatchNotFound);
                }
                decimal portions = batch.PlannedQuantity ?? batch.PlannedQty ?? 0m;
                decimal? std = await CostingRules.StandardPerPortionAsync(db, batch.DishId, batch.StartDate);
                var costIssues = await ProductionRules.IssuesOf(db, batch).Where(i => i.Status == MaterialIssueStatus.Issued).ToListAsync();
                var costShares = await ProductionRules.IssueSharesAsync(db, batch, costIssues);
                var issueIds = costIssues.Select(i => i.Id).ToList();
                var lines = await db.MaterialIssueLine.AsNoTracking().Where(l => issueIds.Contains(l.MaterialIssueId) && !l.IsDeleted).ToListAsync();
                var model = new BatchMaterialCostModel
                {
                    StandardPerServing = std, StandardTotal = std != null ? Math.Round(std.Value * portions, 0) : null,
                };
                if (lines.Count == 0)
                {
                    model.Estimated = true;
                    model.IssuedCost = model.StandardTotal;
                    model.PerServing = std;
                    return Result<BatchMaterialCostModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
                }
                var lotIds = lines.Select(l => l.MaterialLotId ?? l.LotId).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
                var prices = await db.MaterialLot.AsNoTracking().Where(l => lotIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.UnitCost);
                var names = await db.Ingredient.AsNoTracking().Where(i => lines.Select(l => l.IngredientId).Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
                var byIngredient = new Dictionary<Guid, decimal>();
                foreach (var l in lines)
                {
                    decimal? price = (l.MaterialLotId ?? l.LotId) is { } lot ? prices.GetValueOrDefault(lot) : null;
                    if (price is not > 0)
                    {
                        model.LinesWithoutPrice++;
                        continue;
                    }
                    byIngredient[l.IngredientId] = byIngredient.GetValueOrDefault(l.IngredientId) + l.Quantity * costShares.GetValueOrDefault(l.MaterialIssueId, 1m) * price.Value;
                }
                decimal total = Math.Round(byIngredient.Values.Sum(), 0);
                model.IssuedCost = total;
                model.PerServing = portions > 0 ? Math.Round(total / portions, 0) : null;
                if (model.PerServing is { } ps && std is > 0)
                {
                    model.DifferencePercent = Math.Round((ps - std.Value) / std.Value * 100m, 1);
                }
                if (byIngredient.Count != 0 && total > 0)
                {
                    var top = byIngredient.OrderByDescending(x => x.Value).First();
                    model.Reason = $"{names.GetValueOrDefault(top.Key)} chiếm {Math.Round(top.Value / total * 100m, 0)} % chi phí";
                }
                if (model.LinesWithoutPrice > 0)
                {
                    model.Reason = (model.Reason == null ? string.Empty : model.Reason + " · ") + $"{model.LinesWithoutPrice} dòng chưa có đơn giá lô";
                }
                return Result<BatchMaterialCostModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMaterialCost: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// D-154 g: Xuất phần còn thiếu – các dòng Thiếu / Chưa xuất (số sửa được), gom theo kho → mỗi kho 1 phiếu xuất Nháp (FEFO tự phân bổ lô khi lập nháp,
        /// nhân viên kho quét tem đối chiếu), Note ghi số mẻ như phiếu tự động (IssuesOf). Nguyên liệu đã nằm trong phiếu nháp chưa ghi sổ → bỏ qua, báo lại. Không tự ghi sổ.
        /// </summary>
        public async Task<IResult<BatchIssueShortageResult>> IssueShortage(BatchIssueShortageRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var board = await MaterialBoardAsync(request.Id);
                if (board == null)
                {
                    return Fail(ConstantHelper.Message.BatchNotFound);
                }
                if (!board.CanIssue)
                {
                    return Fail($"Mẻ {board.BatchNumber} đang {ProductionBatchStatus.Label(board.BatchStatus)} – không xuất thêm nguyên liệu");
                }
                var db = _unitOfWork.DbContext;
                var batch = await db.ProductionBatch.AsNoTracking().FirstAsync(b => b.Id == request.Id);
                var order = await db.ProductionOrder.AsNoTracking().FirstAsync(o => o.Id == batch.ProductionOrderId);
                var result = new BatchIssueShortageResult();
                var plan = new List<(Guid Warehouse, MaterialIssueCreateLineRequest Line)>();
                foreach (var req in (request.ListLine ?? []).Where(l => l.Quantity > 0).GroupBy(l => l.IngredientId).Select(g => g.Last()))
                {
                    var line = board.ListLine.FirstOrDefault(l => l.IngredientId == req.IngredientId);
                    if (line == null)
                    {
                        result.ListSkipped.Add("Nguyên liệu không thuộc công thức của mẻ – bỏ qua");
                        continue;
                    }
                    if (line.DraftIssueNumber != null)
                    {
                        result.ListSkipped.Add($"{line.IngredientName}: đã có trong phiếu nháp {line.DraftIssueNumber} – ghi sổ phiếu đó");
                        continue;
                    }
                    if (line.Status is not ("short" or "none"))
                    {
                        result.ListSkipped.Add($"{line.IngredientName}: {line.StatusName} – không cần xuất thêm");
                        continue;
                    }
                    Guid? wh = req.WarehouseId ?? line.WarehouseId;
                    if (wh == null || line.UnitId == null)
                    {
                        result.ListSkipped.Add($"{line.IngredientName}: chưa xác định kho xuất – chọn kho");
                        continue;
                    }
                    decimal q = line.IsCountUnit ? Math.Ceiling(req.Quantity) : ProductionRules.Ceil4(req.Quantity);
                    plan.Add((wh.Value, new MaterialIssueCreateLineRequest { IngredientId = line.IngredientId, Quantity = q, UnitId = line.UnitId }));
                }
                if (plan.Count == 0)
                {
                    return Fail(result.ListSkipped.Count != 0 ? string.Join("; ", result.ListSkipped) : "Không có nguyên liệu nào cần xuất");
                }
                var warehouseNames = await db.Warehouse.AsNoTracking().Where(w => plan.Select(p => p.Warehouse).Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name ?? w.Code);
                string note = $"{ProductionCode.IssueBatchTag}{Number(batch)} – lệnh SX {order.ProductionOrderNumber ?? order.ProductionOrderNo} – xuất phần còn thiếu";
                foreach (var g in plan.GroupBy(p => p.Warehouse))
                {
                    var created = await _materialIssueService.Create(new MaterialIssueCreateRequest
                    {
                        WarehouseId = g.Key, ProductionOrderId = order.Id, IssueDate = _clock.Now, ListLine = [.. g.Select(p => p.Line)],
                        // XK-1 (D-195 b): xuất phần còn thiếu của mẻ = phiếu Bổ sung (gắn mẻ) – Chứng từ kho lọc Nguồn "Bổ sung".
                        IssueKind = MaterialIssueKind.Extra, ProductionBatchId = batch.Id, Reason = "xuất phần còn thiếu",
                    });
                    if (created.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || created.Data?.MaterialIssue == null)
                    {
                        return Fail(created.ResponseMessage ?? ConstantHelper.Message.InternalServer);
                    }
                    var mi = created.Data.MaterialIssue;
                    result.ListCreated.Add(new BatchMaterialIssueModel
                    {
                        Id = mi.Id, IssueNumber = mi.IssueNumber ?? mi.IssueNo, Status = mi.Status, StatusName = MaterialIssueStatus.Label(mi.Status),
                        WarehouseId = g.Key, WarehouseName = warehouseNames.GetValueOrDefault(g.Key), LineCount = g.Count(), At = mi.CreatedDate,
                    });
                }
                _unitOfWork.CommitTransaction();
                return Result<BatchIssueShortageResult>.Success(result, $"Đã tạo {result.ListCreated.Count} phiếu xuất nháp – chờ nhân viên kho quét tem, ghi sổ");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " IssueShortage: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }

            IResult<BatchIssueShortageResult> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Result<BatchIssueShortageResult>.Fail(message);
            }
        }
    }
}

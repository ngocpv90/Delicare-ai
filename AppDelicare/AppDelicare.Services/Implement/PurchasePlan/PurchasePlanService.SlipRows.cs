using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement.PurchasePlan
{
    public sealed partial class PurchasePlanService
    {
        /// <summary>
        /// MH-1.4 (D-217 e): dòng "+ Thêm nguyên liệu" / lập tay. Không có nguyên liệu → danh sách nguyên liệu có giá NCC còn hiệu lực;
        /// có → mỗi nguyên liệu × ngày giao một dòng số 0 với NCC gợi ý (SupplierPick, cùng hạt giống của lần mở phiếu) + giá + mốc giá trước.
        /// </summary>
        public async Task<IResult<PurchaseSlipRowsModel>> GetSlipRows(PurchaseSlipRowsRequest request)
        {
            try
            {
                request ??= new PurchaseSlipRowsRequest();
                var db = unitOfWork.DbContext;
                DateTime today = clock.Today;
                var model = new PurchaseSlipRowsModel();
                var units = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Symbol ?? u.Name ?? u.Code ?? string.Empty);
                Guid UnitOf(AppDelicare.Model.Entity.Ingredient i) => i.BaseUnitId is { } b && b != Guid.Empty ? b : i.BaseUomId ?? Guid.Empty;
                if (request.ListIngredientId.Count == 0)
                {
                    var priced = db.SupplierMaterial.AsNoTracking().Where(m => !m.IsDeleted && (m.Status == null || m.Status == "Active") && m.UnitPrice > 0
                        && (m.EffectiveTo == null || m.EffectiveTo >= today)).Select(m => m.IngredientId);
                    var ings = await db.Ingredient.AsNoTracking().Where(i => !i.IsDeleted && priced.Contains(i.Id)).OrderBy(i => i.Name).ToListAsync();
                    model.ListIngredient = [.. ings.Where(i => UnitOf(i) != Guid.Empty).Select(i => new PurchaseSlipIngredientOptionModel { Id = i.Id, Name = i.Name, UnitId = UnitOf(i), UnitName = units.GetValueOrDefault(UnitOf(i)) })];
                    return Result<PurchaseSlipRowsModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
                }
                var ingIds = request.ListIngredientId.Distinct().Take(200).ToList();
                var days = request.ListDay.Select(d => d.Date).Where(d => d > today).Distinct().OrderBy(d => d).Take(31).ToList();
                var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id) && !i.IsDeleted).ToDictionaryAsync(i => i.Id);
                var keyed = (from id in ingIds where ingredients.ContainsKey(id) && UnitOf(ingredients[id]) != Guid.Empty from d in days select (Key: Guid.NewGuid(), Ing: ingredients[id], Day: d)).ToList();
                var picks = await SupplierPick.SuggestAsync(db, uomConversionService, _rules, today,
                    [.. keyed.Select(k => new SupplierPick.Need(k.Key, k.Ing.Id, 1m, UnitOf(k.Ing), k.Day))], _plan.SplitMaxCorrectionPct, request.PickSeed ?? 0);
                var history = await PurchaseLineCheck.HistoryAsync(db, _rules, ingIds, today);
                foreach (var (key, ing, day) in keyed)
                {
                    var pick = picks.GetValueOrDefault(key);
                    var cards = (pick?.ListAllCard ?? []).Concat(pick?.ListCard ?? []).Where(c => c.PriceId != null && c.PricePerLineUnit > 0).GroupBy(c => c.SupplierId).Select(g => g.First()).ToList();
                    Guid unit = UnitOf(ing);
                    var line = new PurchaseSlipDraftLineModel
                    {
                        Date = day, IngredientId = ing.Id, IngredientName = ing.Name, UnitId = unit, UnitName = units.GetValueOrDefault(unit),
                        ListSupplier = [.. cards.Select(c => new PurchaseSlipSupplierOptionModel { SupplierId = c.SupplierId, SupplierName = c.SupplierName, UnitPrice = Math.Round(c.PricePerLineUnit ?? 0m, 4), Suggested = c.Suggested, Eligible = c.Eligible })
                            .OrderByDescending(o => o.Suggested).ThenBy(o => o.UnitPrice)],
                    };
                    var opt = line.ListSupplier.FirstOrDefault(o => o.SupplierId == pick?.SupplierId) ?? line.ListSupplier.FirstOrDefault();
                    line.SupplierId = opt?.SupplierId;
                    line.SupplierName = opt?.SupplierName;
                    line.UnitPrice = opt?.UnitPrice;
                    if (pick != null && opt != null && opt.SupplierId == pick.SupplierId)
                    {
                        line.PickBasis = pick.PickBasis; line.PickBasisText = pick.PickBasisText; line.PriceOverCheapestPct = pick.PriceOverCheapestPct; line.PriceWarning = pick.PriceWarning;
                    }
                    if (line.ListSupplier.Count == 0)
                    {
                        line.NoPriceReason = pick?.Reason ?? "Chưa có giá nhà cung cấp còn hiệu lực";
                    }
                    var r = history.GetValueOrDefault((ing.Id, unit));
                    line.RefUnitPrice = r?.AvgPrice;
                    line.RefAmount = r?.AvgAmount;
                    line.RefCount = r?.Count ?? 0;
                    model.ListLine.Add(line);
                }
                return Result<PurchaseSlipRowsModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSlipRows: ", ex.ToString()));
                return Result<PurchaseSlipRowsModel>.Fail(ConstantHelper.Message.InternalServer);
            }
        }
    }
}

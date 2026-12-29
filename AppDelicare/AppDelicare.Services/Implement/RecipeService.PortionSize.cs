using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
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
    /// DLM-2, DLM-3 (D-230 a–g): định lượng thành phẩm 1 suất của món ngay trên tab Công thức – xem thử theo số gam / số cái bất kỳ, lưu vào bản nháp (tự tạo bản mới).
    /// Gửi duyệt, chọn ngày, áp dụng, hậu kiểm, hoàn tác dùng đúng luồng công thức đang có (Submit / ApplyNow / Decide).
    /// </summary>
    public partial class RecipeService
    {
        private static readonly string[] OpenRecipeStatus = [RecipeStatus.Draft, RecipeStatus.PendingApproval, RecipeStatus.Approved];

        /// <summary>DLM-4 (D-230 h): công tắc và khoảng cho phép – giao diện dùng để ẩn / hiện màn định lượng 1 suất.</summary>
        public IResult<DishPortionConfigModel> GetPortionConfig() => Result<DishPortionConfigModel>.Success(
            new DishPortionConfigModel { Enabled = _rules.DishPortion.Enabled, MinPct = _rules.DishPortion.MinPct, MaxPct = _rules.DishPortion.MaxPct }, ConstantHelper.Message.GetAllSuccessfully);

        /// <summary>KHT-FINAL: bộ lọc "Chưa khai hao nấu / nở" ở danh sách Món ăn – công thức đang áp dụng của món đang dùng. Cùng hàm với cảnh báo trên tab Công thức.</summary>
        public async Task<IResults<DishCookGapModel>> GetCookGaps()
        {
            try
            {
                var db = _unitOfWork.DbContext;
                List<DishCookGapModel> list = [];
                if (_rules.DishPortion.Enabled)
                {
                    var units = await DishPortionRules.LoadUnitsAsync(db);
                    var rows = await (from r in db.Recipe.AsNoTracking()
                                      join d in db.Dish.AsNoTracking() on r.DishId equals d.Id
                                      join l in db.RecipeLine.AsNoTracking() on r.Id equals l.RecipeId
                                      join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                                      where !r.IsDeleted && r.IsActive && !d.IsDeleted && d.Status != "Inactive" && !l.IsDeleted && l.Quantity > 0
                                      select new { r.DishId, l.IngredientId, l.UnitId, l.UomId, l.ExpectedWasteRate, l.YieldPercent }).ToListAsync();
                    var ings = await IngredientKindsAsync(db, [.. rows.Select(x => x.IngredientId).Distinct()]);
                    list = [.. rows.Select(x => (x.DishId, Kind: ings.GetValueOrDefault(x.IngredientId), Row: x))
                        .Select(x => (x.DishId, x.Kind.Name, Gap: DishPortionRules.CookGap(x.Kind.Name, x.Kind.Category, units.IsCount(x.Row.UnitId != Guid.Empty ? x.Row.UnitId : x.Row.UomId), x.Row.ExpectedWasteRate, x.Row.YieldPercent)))
                        .Where(x => x.Gap != null).GroupBy(x => x.DishId).Select(g => new DishCookGapModel
                        {
                            DishId = g.Key,
                            ListCook = [.. g.Where(x => x.Gap == DishPortionRules.GapCook).Select(x => x.Name ?? string.Empty).Distinct()],
                            ListSwell = [.. g.Where(x => x.Gap == DishPortionRules.GapSwell).Select(x => x.Name ?? string.Empty).Distinct()],
                        })];
                }
                return new Results<DishCookGapModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCookGaps: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Tên + nhóm nguyên liệu; hàng đã sơ chế chưa phân nhóm → lấy nhóm của nguyên liệu gốc.</summary>
        private static async Task<Dictionary<Guid, (string? Name, string? Category)>> IngredientKindsAsync(Data.Connection.DatabaseContext db, IReadOnlyCollection<Guid> ids)
        {
            var ings = await db.Ingredient.AsNoTracking().Where(i => ids.Contains(i.Id)).Select(i => new { i.Id, i.Name, Cat = i.IngredientCategoryId ?? i.CategoryId, i.SourceIngredientId }).ToListAsync();
            var sources = ings.Where(i => i.Cat == null && i.SourceIngredientId != null).Select(i => i.SourceIngredientId!.Value).ToList();
            var srcCats = await db.Ingredient.AsNoTracking().Where(i => sources.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.IngredientCategoryId ?? i.CategoryId);
            var cats = await db.IngredientCategory.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
            return ings.ToDictionary(i => i.Id, i => (i.Name, (i.Cat ?? (i.SourceIngredientId is { } s ? srcCats.GetValueOrDefault(s) : null)) is { } c ? cats.GetValueOrDefault(c) : null));
        }

        public async Task<IResult<DishPortionModel>> GetPortion(Guid dishId, decimal? size)
        {
            try
            {
                var (model, error, _, _) = await BuildPortionAsync(new DishPortionRequest { DishId = dishId, Size = size });
                return model == null ? Result<DishPortionModel>.Fail(error!) : Result<DishPortionModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetPortion: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Tính thử thay đổi chưa lưu (cùng hàm với giá thành chuẩn). Không ghi.</summary>
        public async Task<IResult<DishPortionModel>> PreviewPortion(DishPortionRequest request)
        {
            try
            {
                var (model, error, _, _) = await BuildPortionAsync(request);
                return model == null ? Result<DishPortionModel>.Fail(error!) : Result<DishPortionModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PreviewPortion: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// D-230 (f, g): ghi định lượng vào bản nháp đang mở, chưa có thì tự tạo bản mới chép từ bản đang áp dụng. Trả mã bản nháp để gửi duyệt.
        /// </summary>
        public async Task<IResult<Guid>> SavePortion(DishPortionRequest request)
        {
            try
            {
                if (!_rules.DishPortion.Enabled)
                {
                    return Result<Guid>.Fail(ConstantHelper.Message.DishPortionOff);
                }
                var (model, error, baseRecipe, lines) = await BuildPortionAsync(request);
                if (model == null || baseRecipe == null)
                {
                    return Result<Guid>.Fail(error ?? ConstantHelper.Message.RecipeNeedsLine);
                }
                if (baseRecipe.Status is RecipeStatus.PendingApproval or RecipeStatus.Approved)
                {
                    return Result<Guid>.Fail(string.Format(ConstantHelper.Message.DishPortionPending, baseRecipe.VersionCode));
                }
                Guid draftId = baseRecipe.Id;
                if (baseRecipe.Status != RecipeStatus.Draft)
                {
                    var created = await CreateVersion(new RecipeVersionRequest { DishId = request.DishId, CopyFromRecipeId = baseRecipe.Id });
                    if (created.ResponseCode != 200 || created.Data == null)
                    {
                        return Result<Guid>.Fail(created.ResponseMessage ?? ConstantHelper.Message.InternalServer);
                    }
                    draftId = created.Data.Id;
                }
                using var tran = await _unitOfWork.OpenTransaction();
                try
                {
                    var draft = _unitOfWork.RecipeRepository.GetSingle(r => r.Id == draftId && !r.IsDeleted)!;
                    draft.PortionSize = model.Size;
                    _unitOfWork.RecipeRepository.Update(draft);
                    var stored = await _unitOfWork.RecipeLineRepository.GetAll().Where(l => l.RecipeId == draftId && !l.IsDeleted).ToListAsync();
                    foreach (var l in lines)
                    {
                        // Bản mới chép có mã dòng khác → ghép theo nguyên liệu + thứ tự.
                        var target = stored.FirstOrDefault(s => s.Id == l.Id) ?? stored.FirstOrDefault(s => s.IngredientId == l.IngredientId && s.SequenceNo == l.SequenceNo && s.SortOrder == l.SortOrder);
                        if (target == null || (target.Quantity == l.Quantity && target.ExpectedWasteRate == l.ExpectedWasteRate && target.YieldPercent == l.YieldPercent && target.WastePercent == l.WastePercent))
                        {
                            continue;
                        }
                        (target.Quantity, target.ExpectedWasteRate, target.YieldPercent, target.WastePercent) = (l.Quantity, l.ExpectedWasteRate, l.YieldPercent, l.WastePercent);
                        _unitOfWork.RecipeLineRepository.Update(target);
                    }
                    await _unitOfWork.RecipeRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    _unitOfWork.CommitTransaction();
                }
                catch
                {
                    _unitOfWork.RollbackTransaction();
                    throw;
                }
                return Result<Guid>.Success(draftId, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SavePortion: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>DLM-3: xóa mềm bản nháp đang mở cùng các dòng của nó. Chỉ bản Nháp và khi món còn công thức đang áp dụng.</summary>
        public async Task<IResult<bool>> DiscardPortion(Guid dishId)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var versions = await _unitOfWork.RecipeRepository.GetAll().Where(r => r.DishId == dishId && !r.IsDeleted).ToListAsync();
                var draft = versions.FirstOrDefault(r => r.Status == RecipeStatus.Draft);
                string? error = !_rules.DishPortion.Enabled ? ConstantHelper.Message.DishPortionOff
                    : draft == null || !versions.Any(r => r.IsActive && r.Id != draft.Id) ? ConstantHelper.Message.RecordNotFoundMessage : null;
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(error, false);
                }
                foreach (var line in await _unitOfWork.RecipeLineRepository.GetAll().Where(l => l.RecipeId == draft!.Id && !l.IsDeleted).ToListAsync())
                {
                    _unitOfWork.RecipeLineRepository.Update(line);
                }
                _unitOfWork.RecipeRepository.Update(draft!);
                await _unitOfWork.RecipeRepository.CommitAsync(ConstantHelper.TypeSave.Delete);
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, ConstantHelper.Message.DeleteSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DiscardPortion: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// DLM-5, DLM-6 (D-230 t): chi phí nguyên liệu của <b>1 phần món</b> theo công thức hiệu lực tại ngày – chuẩn và từng cỡ suất yêu cầu. Cùng hàm với giá thành chuẩn (<see cref="CostLinesAsync"/>).
        /// null = món chưa có công thức.
        /// </summary>
        public async Task<(decimal Standard, List<decimal> Costs)?> PortionCostsAsync(Guid dishId, DateTime date, IReadOnlyList<(decimal PerMeal, decimal? Size, decimal? StandardSize)> sizes)
        {
            var db = _unitOfWork.DbContext;
            var (recipe, _, snapshot) = await ProductionRules.SelectRecipeAsync(db, dishId, date.Date, _rules.DishPortion.Enabled);
            if (recipe == null || snapshot.Count == 0)
            {
                return null;
            }
            decimal servings = recipe.StandardOutputQty is > 0 ? recipe.StandardOutputQty.Value : _rules.RecipeStandardServings;
            var units = await DishPortionRules.LoadUnitsAsync(db);
            Guid? dishUnit = await db.Dish.AsNoTracking().Where(d => d.Id == dishId).Select(d => d.DefaultUnitId).FirstOrDefaultAsync();
            DishPortionRules.Line[] basis = [.. snapshot.Select(l => new DishPortionRules.Line(l.Quantity, l.UnitId))];
            async Task<decimal> CostAsync(decimal[]? f) => (await CostLinesAsync(recipe.Id, [.. snapshot.Select((l, i) => new RecipeLine
            {
                Id = Guid.NewGuid(), RecipeId = recipe.Id, IngredientId = l.IngredientId, UnitId = l.UnitId, UomId = l.UnitId, Quantity = l.Quantity * (f?[i] ?? 1m),
                WastePercent = l.WastePercent, ExpectedWasteRate = l.ExpectedWasteRate, YieldPercent = l.YieldPercent,
            })], servings, 1, date.Date)).CostPerMeal;
            decimal standard = await CostAsync(null);
            var costs = new List<decimal>(sizes.Count);
            foreach (var (perMeal, size, standardSize) in sizes)
            {
                var f = SpecialPortions.SizeFactors(units, perMeal, size, standardSize, servings, recipe.PortionSize, units.IsCount(dishUnit), dishUnit, basis);
                costs.Add(f == null ? standard : await CostAsync(f));
            }
            return (standard, costs);
        }

        private async Task<(DishPortionModel? Model, string? Error, Recipe? Base, List<RecipeLine> Lines)> BuildPortionAsync(DishPortionRequest request)
        {
            var db = _unitOfWork.DbContext;
            var dish = await db.Dish.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.DishId && !d.IsDeleted);
            if (dish == null)
            {
                return (null, ConstantHelper.Message.RecordNotFoundMessage, null, []);
            }
            var units = await DishPortionRules.LoadUnitsAsync(db);
            var unitNames = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code ?? string.Empty);
            bool byPiece = units.IsCount(dish.DefaultUnitId);
            var model = new DishPortionModel
            {
                Enabled = _rules.DishPortion.Enabled, DishId = dish.Id, DishCode = dish.Code, DishName = dish.Name, ByPiece = byPiece,
                UnitName = dish.DefaultUnitId is { } du && unitNames.TryGetValue(du, out var dn) && (byPiece || !dn.StartsWith("Gam", StringComparison.OrdinalIgnoreCase)) ? dn.ToLowerInvariant() : "g",
                EarliestDate = await EarliestApplyDateAsync(dish.Id),
            };
            var versions = await db.Recipe.AsNoTracking().Where(r => r.DishId == dish.Id && !r.IsDeleted).OrderByDescending(r => r.VersionNo).ToListAsync();
            var active = versions.FirstOrDefault(r => r.IsActive);
            var current = versions.FirstOrDefault(r => OpenRecipeStatus.Contains(r.Status)) ?? active;
            if (current == null)
            {
                return (model, null, null, []); // chưa có công thức – màn hiện nút tạo bản mới như cũ
            }
            var ids = new[] { current.Id, active?.Id ?? current.Id };
            var all = await db.RecipeLine.AsNoTracking().Where(l => ids.Contains(l.RecipeId) && !l.IsDeleted).OrderBy(l => l.SortOrder).ThenBy(l => l.SequenceNo).ToListAsync();
            var lines = all.Where(l => l.RecipeId == current.Id).ToList();
            var oldLines = active == null ? [] : active.Id == current.Id ? lines.Select(Clone).ToList() : all.Where(l => l.RecipeId == active.Id).ToList();
            decimal servings = Servings(current), oldServings = active == null ? servings : Servings(active);

            model.RecipeId = current.Id;
            (model.VersionCode, model.Status, model.EffectiveFrom) = (current.VersionCode ?? "V" + current.VersionNo, current.Status, current.EffectiveFrom);
            (model.ActiveRecipeId, model.ActiveVersionCode, model.Declared) = (active?.Id, active == null ? null : active.VersionCode ?? "V" + active.VersionNo, active?.PortionSize is > 0);
            decimal suggest = Suggest(dish, byPiece, oldLines.Count != 0 ? oldLines : lines, oldLines.Count != 0 ? oldServings : servings, units);
            model.CurrentSize = active?.PortionSize is > 0 ? active.PortionSize.Value : suggest;
            // Bản chưa khai: khai lần đầu chỉ ghi số, KHÔNG co giãn dòng (dòng đang ghi là lượng của chính suất đó).
            decimal? declared = current.PortionSize is > 0 ? current.PortionSize : null;
            decimal size = request.Size ?? declared ?? model.CurrentSize;
            decimal pivot = model.Declared ? model.CurrentSize : declared ?? 0m;
            (model.MinSize, model.MaxSize) = pivot > 0
                ? (Math.Max(byPiece ? 1m : 0.01m, Bound(pivot * _rules.DishPortion.MinPct / 100m, byPiece, up: true)), Bound(pivot * _rules.DishPortion.MaxPct / 100m, byPiece, up: false))
                : (byPiece ? 1m : 0.01m, byPiece ? 100m : 5000m);
            string? error = size < model.MinSize || size > model.MaxSize
                ? string.Format(ConstantHelper.Message.DishPortionRange, DishPortionRules.Text(model.MinSize, model.UnitName), DishPortionRules.Text(model.MaxSize, model.UnitName),
                    _rules.DishPortion.MinPct.ToString("0"), _rules.DishPortion.MaxPct.ToString("0"), DishPortionRules.Text(pivot > 0 ? pivot : model.CurrentSize, model.UnitName))
                : byPiece && size != Math.Floor(size) ? string.Format(ConstantHelper.Message.DishPortionPieceInteger, model.UnitName) : null;
            if (error != null && (request.Size != null || request.ListLine.Count != 0))
            {
                return (null, error, current, lines);
            }
            model.Size = size;
            var names = await db.Ingredient.AsNoTracking().Where(i => all.Select(l => l.IngredientId).Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
            if (declared is { } from)
            {
                var f = DishPortionRules.Factors([.. lines.Select(l => new DishPortionRules.Line(l.Quantity, UnitOf(l)))], servings, from, size, dish.DefaultUnitId, units);
                for (int i = 0; i < lines.Count; i++)
                {
                    lines[i].Quantity = Stored(lines[i].Quantity * f[i], units.IsCount(UnitOf(lines[i])));
                }
            }
            foreach (var edit in request.ListLine)
            {
                var line = lines.FirstOrDefault(l => l.IngredientId == edit.IngredientId && l.Quantity > 0) ?? lines.FirstOrDefault(l => l.IngredientId == edit.IngredientId && string.IsNullOrWhiteSpace(l.SubstituteGroup));
                if (line == null)
                {
                    continue;
                }
                string? name = names.GetValueOrDefault(line.IngredientId);
                if (edit.Swell is { } sw && sw != 0m && (sw < 1m || sw > 5m))
                {
                    return (null, string.Format(ConstantHelper.Message.DishPortionSwellRange, name), current, lines);
                }
                if (edit.CookWastePercent is < 0m or >= 90m || edit.PrepWastePercent is < 0m or >= 90m)
                {
                    return (null, string.Format(ConstantHelper.Message.DishPortionLoss, name), current, lines);
                }
                if (edit.Cooked is { } cooked)
                {
                    if (cooked <= 0)
                    {
                        return (null, ConstantHelper.Message.QuantityMustBePositive, current, lines);
                    }
                    line.Quantity = Stored(cooked * servings / DisplayFactor(unitNames.GetValueOrDefault(UnitOf(line)), units, UnitOf(line)), units.IsCount(UnitOf(line)));
                }
                if (edit.Swell is { } swell)
                {
                    line.YieldPercent = swell > 1m ? swell * 100m : null;
                    if (swell > 1m)
                    {
                        line.ExpectedWasteRate = 0m;
                    }
                }
                line.ExpectedWasteRate = edit.CookWastePercent != null && line.YieldPercent is not > 100m ? edit.CookWastePercent : line.ExpectedWasteRate;
                line.WastePercent = edit.PrepWastePercent ?? line.WastePercent;
            }

            var kinds = await IngredientKindsAsync(db, [.. lines.Select(l => l.IngredientId).Distinct()]);
            DateTime day = _clock.Today;
            var cost = await CostLinesAsync(current.Id, lines, servings, 1, day);
            var oldCost = oldLines.Count == 0 ? null : await CostLinesAsync(active!.Id, oldLines, oldServings, 1, day);
            foreach (var l in lines)
            {
                Guid unit = UnitOf(l);
                bool count = units.IsCount(unit);
                decimal k = DisplayFactor(unitNames.GetValueOrDefault(unit), units, unit) / servings;
                var c = cost.ListLine.First(x => x.LineId == l.Id);
                bool sub = !string.IsNullOrWhiteSpace(l.SubstituteGroup) && l.Quantity <= 0;
                var oldLine = sub ? null : oldLines.FirstOrDefault(x => x.IngredientId == l.IngredientId && x.Quantity > 0);
                var oc = oldLine == null ? null : oldCost!.ListLine.First(x => x.LineId == oldLine.Id);
                decimal ok = oldLine == null ? 0m : DisplayFactor(unitNames.GetValueOrDefault(UnitOf(oldLine)), units, UnitOf(oldLine)) / oldServings;
                model.ListLine.Add(new DishPortionLineModel
                {
                    LineId = l.Id, IngredientId = l.IngredientId, IngredientName = c.IngredientName, IsCount = count, Fixed = count && !byPiece && !sub, IsSubstitute = sub,
                    UnitName = DisplayUnit(unitNames.GetValueOrDefault(unit), units, unit), Cooked = Math.Round(l.Quantity * k, 6), CurrentCooked = oldLine == null ? null : Math.Round(oldLine.Quantity * ok, 6),
                    CookWastePercent = l.YieldPercent > 100m ? 0m : l.ExpectedWasteRate ?? 0m, Swell = l.YieldPercent > 100m ? l.YieldPercent / 100m : null,
                    PrepWastePercent = c.PrepWastePercent ?? 0m, PrepWasteSource = c.PrepWasteSource, Raw = Math.Round(c.GrossExact * k, 6), CurrentRaw = oc == null ? null : Math.Round(oc.GrossExact * ok, 6),
                    UnitPrice = c.UnitPrice, PriceUnitName = c.PriceUnitId is { } pu ? unitNames.GetValueOrDefault(pu) : null,
                    Amount = c.Amount == null ? null : Math.Round(c.Amount.Value / servings, 2), CurrentAmount = oc?.Amount == null ? null : Math.Round(oc.Amount.Value / oldServings, 2),
                    Warning = sub ? null : c.Warning,
                    CookGap = sub ? null : DishPortionRules.CookGap(c.IngredientName, kinds.GetValueOrDefault(l.IngredientId).Category, count, l.ExpectedWasteRate, l.YieldPercent), SubstituteGroup = l.SubstituteGroup, MaxSharePct = l.MaxSharePct,
                });
            }
            model.RawWeight = model.ListLine.Where(l => l.UnitName == "g").Sum(l => l.Raw);
            model.CurrentRawWeight = oldLines.Count == 0 ? 0m : oldLines.Where(l => units.Grams.ContainsKey(UnitOf(l)) && !units.IsCount(UnitOf(l)))
                .Sum(l => Math.Round(oldCost!.ListLine.First(x => x.LineId == l.Id).GrossExact * units.Grams[UnitOf(l)] / oldServings, 6));
            model.CostPerServing = cost.CostPerMeal;
            model.CurrentCostPerServing = oldCost?.CostPerMeal;
            model.CostComplete = lines.Where(l => l.Quantity > 0).All(l => cost.ListLine.First(x => x.LineId == l.Id).Warning == null);
            model.Changed = active != null && (size != model.CurrentSize || model.ListLine.Any(l => !l.IsSubstitute && (l.CurrentCooked != l.Cooked || l.CurrentRaw != l.Raw)));
            model.ListMeal = await MealFcAsync(dish.Id, byPiece, model);
            return (model, null, current, lines);

            decimal Servings(Recipe r) => r.StandardOutputQty is > 0 ? r.StandardOutputQty.Value : _rules.RecipeStandardServings;
        }

        private static Guid UnitOf(RecipeLine l) => l.UnitId != Guid.Empty ? l.UnitId : l.UomId;

        private static RecipeLine Clone(RecipeLine l) => new()
        {
            Id = l.Id, RecipeId = l.RecipeId, IngredientId = l.IngredientId, Quantity = l.Quantity, UnitId = l.UnitId, UomId = l.UomId, WastePercent = l.WastePercent, ExpectedWasteRate = l.ExpectedWasteRate,
            YieldPercent = l.YieldPercent, SequenceNo = l.SequenceNo, SortOrder = l.SortOrder, SubstituteGroup = l.SubstituteGroup, MaxSharePct = l.MaxSharePct,
        };

        /// <summary>Số ghi vào công thức: 6 số lẻ như cột; nguyên liệu đếm được là số nguyên (KBEP-1).</summary>
        private static decimal Stored(decimal quantity, bool count) => count ? Math.Max(1m, Math.Round(quantity, 0, MidpointRounding.AwayFromZero)) * (quantity > 0 ? 1m : 0m) : Math.Round(quantity, 6);

        private static decimal Bound(decimal v, bool byPiece, bool up) => !byPiece ? Math.Round(v, 2) : up ? Math.Ceiling(v) : Math.Floor(v);

        private static decimal DisplayFactor(string? unitName, DishPortionRules.Units units, Guid unit)
            => units.IsCount(unit) ? 1m : units.Grams.TryGetValue(unit, out decimal g) ? g : IsLitre(unitName) ? 1000m : 1m;

        private static string? DisplayUnit(string? unitName, DishPortionRules.Units units, Guid unit)
            => units.IsCount(unit) ? unitName?.ToLowerInvariant() : units.Grams.ContainsKey(unit) ? "g" : IsLitre(unitName) || string.Equals(unitName, "Mililít", StringComparison.OrdinalIgnoreCase) ? "ml" : unitName?.ToLowerInvariant();

        private static bool IsLitre(string? unitName) => string.Equals(unitName?.Trim(), "Lít", StringComparison.OrdinalIgnoreCase) || string.Equals(unitName?.Trim(), "l", StringComparison.OrdinalIgnoreCase);

        /// <summary>Định lượng gợi ý cho món chưa khai: số ở hồ sơ món, không có thì tổng lượng chín theo khối lượng (món theo cái = 1).</summary>
        private static decimal Suggest(Dish dish, bool byPiece, List<RecipeLine> lines, decimal servings, DishPortionRules.Units units)
        {
            if (dish.StandardServingSize is > 0)
            {
                return dish.StandardServingSize.Value;
            }
            if (byPiece)
            {
                return 1m;
            }
            decimal grams = lines.Where(l => l.Quantity > 0 && !units.IsCount(UnitOf(l)) && units.Grams.ContainsKey(UnitOf(l))).Sum(l => l.Quantity * units.Grams[UnitOf(l)]);
            return servings > 0 && grams > 0 ? Math.Round(grams / servings, 0, MidpointRounding.AwayFromZero) : 100m;
        }

        /// <summary>
        /// D-230 (f): chi phí nguyên liệu trên giá bán của suất ngày gần nhất (từ hôm nay) có món – cùng cách tính với màn đổi món
        /// (giá vốn các món cùng bữa, lựa chọn ÷ giá hợp đồng bình quân của loại suất).
        /// </summary>
        private async Task<List<DishPortionMealModel>> MealFcAsync(Guid dishId, bool byPiece, DishPortionModel model)
        {
            var db = _unitOfWork.DbContext;
            DateTime today = _clock.Today;
            var spots = await (from l in db.MenuLine.AsNoTracking()
                               join m in db.Menu.AsNoTracking() on l.MenuId equals m.Id
                               where l.DishId == dishId && !l.IsDeleted && !m.IsDeleted && m.MenuType == MenuScope.Common && m.Status != MenuStatus.Expired && m.EffectiveTo != null && m.EffectiveTo >= today && m.EffectiveFrom != null
                               select new { l.MenuId, l.DayOfWeek, l.MealType, Option = l.SequenceNo ?? 1, m.EffectiveFrom, m.EffectiveTo }).Take(60).ToListAsync();
            var next = spots.Select(s => new { s.MenuId, s.DayOfWeek, s.MealType, s.Option, Date = MenuWeekLock.MondayOf(s.EffectiveFrom!.Value).AddDays(Math.Max(1, (int)(s.DayOfWeek ?? 1)) - 1) })
                .Where(s => s.Date >= today && s.MealType != null).OrderBy(s => s.Date).ThenBy(s => s.Option).ToList();
            if (next.Count == 0)
            {
                return [];
            }
            var first = next.Where(s => s.Date == next[0].Date).GroupBy(s => s.MealType).Select(g => g.First()).Take(3).ToList();
            var result = new List<DishPortionMealModel>();
            DateTime monday = MenuWeekLock.MondayOf(next[0].Date), end = monday.AddDays(7);
            foreach (var s in first)
            {
                var lines = await db.MenuLine.AsNoTracking().Where(l => l.MenuId == s.MenuId && !l.IsDeleted && l.MealType == s.MealType && (l.SequenceNo ?? 1) == s.Option && l.DayOfWeek == s.DayOfWeek)
                    .Select(l => new { l.DishId, l.PortionQty }).ToListAsync();
                var ids = lines.Select(l => l.DishId).ToList();
                var costs = await db.Dish.AsNoTracking().Where(d => ids.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.StandardCost ?? 0m);
                decimal other = lines.Where(l => l.DishId != dishId).Sum(l => costs.GetValueOrDefault(l.DishId) * (l.PortionQty ?? 1m));
                // Món theo cái: PortionQty đếm số cái / suất → chi phí = giá 1 cái × số cái (không nhân hai lần định lượng).
                decimal per = lines.Where(l => l.DishId == dishId).Sum(l => l.PortionQty is > 0 ? l.PortionQty.Value : 1m);
                decimal Of(decimal? costPer, decimal sizeOf) => (costPer ?? 0m) * (byPiece && per > 1m && sizeOf > 0 ? per / sizeOf : per);
                string meal = s.MealType!;
                var prices = await (from cm in db.ContractMeal.AsNoTracking()
                                    join c in db.Contract.AsNoTracking() on cm.ContractId equals c.Id
                                    where !cm.IsDeleted && !c.IsDeleted && c.Status == ContractStatus.Active && c.EffectiveFrom < end && (c.EffectiveTo == null || c.EffectiveTo >= monday)
                                          && cm.MealType == meal && cm.UnitPrice != null && cm.UnitPrice > 0
                                    select cm.UnitPrice!.Value).ToListAsync();
                decimal? price = prices.Count == 0 ? null : prices.Average();
                decimal? now = price is > 0 ? Math.Round((other + Of(model.CostPerServing, model.Size)) / price.Value * 100m, 1) : null;
                result.Add(new DishPortionMealModel
                {
                    Date = s.Date, MealType = meal, MealName = MenuService.MealName(meal), OptionNo = s.Option, SellPrice = price == null ? null : Math.Round(price.Value, 0), FcPct = now,
                    CurrentFcPct = price is > 0 && model.CurrentCostPerServing != null ? Math.Round((other + Of(model.CurrentCostPerServing, model.CurrentSize)) / price.Value * 100m, 1) : null,
                    Over = now > _rules.Menu.FcWarnPct,
                });
            }
            return result;
        }

        /// <summary>D-230 (g): định lượng ở hồ sơ món = bản công thức đang áp dụng. Bản áp dụng từ ngày sau: ô ở hồ sơ món đổi vào đúng ngày đó (<see cref="SyncServingSizesAsync"/>).</summary>
        private async Task SyncServingSizeAsync(Recipe recipe)
        {
            if (recipe.PortionSize is > 0 && (recipe.EffectiveFrom == null || recipe.EffectiveFrom.Value.Date <= _clock.Today))
            {
                await SyncServingSizesAsync([recipe.DishId]);
            }
        }

        /// <summary>Ghi định lượng đang hiệu lực hôm nay vào hồ sơ món (null = mọi món). Trả số món đổi.</summary>
        public async Task<int> SyncServingSizesAsync(IReadOnlyCollection<Guid>? dishIds = null)
        {
            var db = _unitOfWork.DbContext;
            var ids = dishIds ?? await db.Recipe.AsNoTracking().Where(r => !r.IsDeleted && r.PortionSize != null).Select(r => r.DishId).Distinct().ToListAsync();
            var sizes = await DishPortionRules.SizesAsync(db, ids, _clock.Today);
            var keys = sizes.Keys.ToList();
            int changed = 0;
            foreach (var d in _unitOfWork.DishRepository.GetAll().Where(d => keys.Contains(d.Id)).ToList().Where(d => d.StandardServingSize != sizes[d.Id]))
            {
                d.StandardServingSize = sizes[d.Id];
                _unitOfWork.DishRepository.Update(d);
                changed++;
            }
            if (changed != 0)
            {
                await _unitOfWork.DishRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            }
            return changed;
        }
    }
}

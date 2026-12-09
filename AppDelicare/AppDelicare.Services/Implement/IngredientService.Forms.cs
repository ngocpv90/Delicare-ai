using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Services.Interface;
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
    /// SCB-1.2 (D-161 a, GAP-SCB-01): một nguyên liệu – 3 dạng. Mã gốc = Thô (RAW, mua vào); mã con Đã sơ chế (PREPPED – công thức dùng, R1)
    /// và Đã nấu (COOKED – chỉ khi có thành phẩm dư) trỏ về mã gốc qua <c>SourceIngredientId</c>. Mã con tự sinh mã NL- (G1), tên "… (sơ chế)" / "… (đã nấu)",
    /// kế thừa nhóm, ĐVT kho, bảo quản; không mua được (chỉ RAW lên chọn nguyên liệu mua hàng – SCB-1.4b mới mở mua thẳng mã sơ chế).
    /// </summary>
    public partial class IngredientService
    {
        public static class ProcessStates
        {
            public const string Raw = "RAW", Prepped = "PREPPED", Cooked = "COOKED";
            public static readonly string[] All = [Raw, Prepped, Cooked];
            public static string Suffix(string state) => state == Prepped ? " (sơ chế)" : state == Cooked ? " (đã nấu)" : "";
        }

        /// <summary>Chuỗi dạng của nguyên liệu <paramref name="id"/> (mã gốc hoặc mã con) – quyền Xem scm-ingredient.</summary>
        public async Task<IResult<IngredientFormsModel>> GetForms(Guid id)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var cur = await db.Ingredient.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted);
                if (cur == null)
                {
                    return Result<IngredientFormsModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                Guid rootId = cur.SourceIngredientId ?? cur.Id;
                var chain = await db.Ingredient.AsNoTracking().Where(i => !i.IsDeleted && (i.Id == rootId || i.SourceIngredientId == rootId)).ToListAsync();
                var root = chain.FirstOrDefault(i => i.Id == rootId) ?? cur;
                var ids = chain.Select(i => i.Id).ToList();
                var unitIds = chain.Select(i => i.BaseUnitId ?? i.BaseUomId).Where(u => u != null).Select(u => u!.Value).Distinct().ToList();
                var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Code ?? u.Name);
                var stock = (await db.InventoryBalance.AsNoTracking().Where(b => ids.Contains(b.IngredientId) && !b.IsDeleted)
                    .Select(b => new { b.IngredientId, b.OnHandQuantity }).ToListAsync())
                    .GroupBy(b => b.IngredientId).ToDictionary(g => g.Key, g => g.Sum(x => x.OnHandQuantity));

                // Hao hụt sơ chế 30 ngày (R3 – theo khối lượng: Σ(trước − sau) / Σ trước) + giá thực / kg sau sơ chế (R13).
                DateTime from = _clock.Today.AddDays(-30);
                var preps = await db.PrepOrder.AsNoTracking()
                    .Where(p => !p.IsDeleted && p.IngredientId == rootId && p.PrepDate >= from && p.Status == "Posted" && p.InputQuantity > 0 && p.OutputQuantity > 0)
                    .Select(p => new { p.InputQuantity, p.OutputQuantity, p.InputAmount }).ToListAsync();
                decimal sumIn = preps.Sum(p => p.InputQuantity ?? 0), sumOut = preps.Sum(p => p.OutputQuantity ?? 0), sumAmt = preps.Sum(p => p.InputAmount ?? 0);

                var model = new IngredientFormsModel
                {
                    RootId = rootId, CurrentId = cur.Id, RequiresPrep = root.RequiresPrep, PrepMode = _rules.Prep.Mode,
                    DefaultHoldHoursPrepped = _rules.Prep.DefaultHoldHoursPrepped, DefaultHoldHoursCooked = _rules.Prep.DefaultHoldHoursCooked,
                    PreppedHoldHours = chain.FirstOrDefault(i => i.ProcessState == ProcessStates.Prepped)?.KitchenHoldHours,
                    CookedHoldHours = chain.FirstOrDefault(i => i.ProcessState == ProcessStates.Cooked)?.KitchenHoldHours,
                };
                foreach (var st in ProcessStates.All)
                {
                    var x = st == ProcessStates.Raw ? root : chain.FirstOrDefault(i => i.SourceIngredientId == rootId && i.ProcessState == st);
                    var item = new IngredientFormItem { ProcessState = st, ProcessStateName = StatusLabels.Vi(st) };
                    if (x != null)
                    {
                        item.Id = x.Id; item.Code = x.Code; item.Name = x.Name; item.Status = x.Status; item.KitchenHoldHours = x.KitchenHoldHours;
                        item.UnitName = (x.BaseUnitId ?? x.BaseUomId) is { } u ? units.GetValueOrDefault(u) : null;
                        item.OnHandQuantity = stock.GetValueOrDefault(x.Id);
                    }
                    if (st == ProcessStates.Prepped && sumIn > 0)
                    {
                        item.PrepCount30 = preps.Count;
                        item.AvgWastePercent30 = Math.Round((sumIn - sumOut) / sumIn * 100m, 2);
                        item.RealUnitCost30 = sumOut > 0 && sumAmt > 0 ? Math.Round(sumAmt / sumOut, 0) : null;
                    }
                    model.ListForm.Add(item);
                }

                // D-162 f: so giá thực mua thô tự sơ chế (giá thô ÷ (1 − hao hụt TB)) với mua thẳng mã sơ chế sẵn (giá NCC của mã Đã sơ chế).
                var preppedItem = model.ListForm.FirstOrDefault(f => f.ProcessState == ProcessStates.Prepped && f.Id != null);
                if (preppedItem != null)
                {
                    DateTime today = _clock.Today;
                    Guid pid = preppedItem.Id!.Value;
                    var prices = await (from sm in db.SupplierMaterial.AsNoTracking()
                                        join s in db.Supplier.AsNoTracking() on sm.SupplierId equals s.Id
                                        where !sm.IsDeleted && (sm.IngredientId == rootId || sm.IngredientId == pid) && sm.UnitPrice > 0
                                            && (sm.Status == null || sm.Status == "Active") && (sm.EffectiveFrom == null || sm.EffectiveFrom <= today) && (sm.EffectiveTo == null || sm.EffectiveTo >= today)
                                        select new { sm.IngredientId, sm.UnitPrice, s.Name }).ToListAsync();
                    var direct = prices.Where(p => p.IngredientId == pid).MinBy(p => p.UnitPrice);
                    var raw = prices.Where(p => p.IngredientId == rootId).MinBy(p => p.UnitPrice);
                    preppedItem.DirectPrice = direct?.UnitPrice;
                    preppedItem.DirectSupplierName = direct?.Name;
                    if (raw != null && preppedItem.AvgWastePercent30 is { } w && w < 100m)
                    {
                        preppedItem.RawRealPrice = Math.Round(raw.UnitPrice!.Value / (1m - w / 100m), 0);
                    }
                    if (preppedItem.DirectPrice != null && preppedItem.RawRealPrice != null)
                    {
                        preppedItem.CheaperWay = preppedItem.DirectPrice < preppedItem.RawRealPrice ? ProcessStates.Prepped : ProcessStates.Raw;
                    }
                }

                Guid? preppedId = chain.FirstOrDefault(i => i.ProcessState == ProcessStates.Prepped)?.Id;
                if (preppedId != null)
                {
                    model.ListRecipe = await (from l in db.RecipeLine.AsNoTracking()
                                              join r in db.Recipe.AsNoTracking() on l.RecipeId equals r.Id
                                              join d in db.Dish.AsNoTracking() on r.DishId equals d.Id
                                              where l.IngredientId == preppedId && !l.IsDeleted && !r.IsDeleted && !d.IsDeleted && r.IsActive
                                              orderby d.Name
                                              select new IngredientFormRecipe
                                              {
                                                  RecipeId = r.Id, DishId = d.Id, DishName = d.Name, VersionCode = r.VersionCode, Quantity = l.Quantity, YieldQuantity = r.YieldQuantity,
                                                  UnitName = db.UnitMeasure.Where(u => u.Id == l.UnitId).Select(u => u.Code ?? u.Name).FirstOrDefault(),
                                              }).Take(50).ToListAsync();
                }
                return Result<IngredientFormsModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetForms: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Tạo mã dạng Đã sơ chế / Đã nấu cho mã gốc – đã có thì trả mã đang có (chạy lại không tạo trùng). Quyền Thêm scm-ingredient.</summary>
        public async Task<IResult<Guid>> CreateForm(IngredientCreateFormRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var (id, error, created) = await CreateFormCore(request.Id, request.ProcessState);
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<Guid>.Fail(error);
                }
                _unitOfWork.CommitTransaction();
                return Result<Guid>.Success(id, created != null ? string.Format(ConstantHelper.Message.IngredientFormCreated, created) : ConstantHelper.Message.IngredientFormExists);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateForm: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// Tạo mã Đã sơ chế cho MỌI nguyên liệu gốc có cờ Cần sơ chế mà chưa có (D-161 a – chạy một lần sau khi bếp đánh dấu, chạy lại = 0 việc).
        /// Trả số mã đã tạo. Quyền Thêm scm-ingredient.
        /// </summary>
        public async Task<IResult<int>> CreatePreppedForms()
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                var todo = await db.Ingredient.AsNoTracking()
                    .Where(i => !i.IsDeleted && i.RequiresPrep && i.ProcessState == ProcessStates.Raw && i.SourceIngredientId == null
                                && !db.Ingredient.Any(c => !c.IsDeleted && c.SourceIngredientId == i.Id && c.ProcessState == ProcessStates.Prepped))
                    .Select(i => i.Id).ToListAsync();
                int n = 0;
                foreach (var rootId in todo)
                {
                    var (_, error, created) = await CreateFormCore(rootId, ProcessStates.Prepped);
                    if (error != null)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<int>.Fail(error);
                    }
                    if (created != null) n++;
                }
                _unitOfWork.CommitTransaction();
                return Result<int>.Success(n, string.Format(ConstantHelper.Message.IngredientPreppedFormsCreated, n));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreatePreppedForms: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Lưu mã thô có cờ Cần sơ chế khi bản cài bật sơ chế (Prep:Mode ≠ OFF) → tự tạo mã Đã sơ chế nếu chưa có (R11: tắt thì không làm gì).</summary>
        private async Task EnsurePreppedOnSave(Ingredient x)
        {
            if (!_rules.Prep.Enabled || !x.RequiresPrep || x.ProcessState != ProcessStates.Raw || x.SourceIngredientId != null) return;
            var (_, error, created) = await CreateFormCore(x.Id, ProcessStates.Prepped);
            if (error == null && created != null) _warning = string.Format(ConstantHelper.Message.IngredientFormCreated, created);
        }

        public async Task<(Guid Id, string? Error)> EnsureFormAsync(Guid id, string processState)
        {
            var (fid, error, _) = await CreateFormCore(id, processState);
            return (fid, error);
        }

        /// <summary>Lõi tạo mã con (trong transaction của người gọi). Trả (id, lỗi, mã vừa tạo – null nếu đã có).</summary>
        private async Task<(Guid Id, string? Error, string? Created)> CreateFormCore(Guid? id, string? processState)
        {
            string state = (processState ?? "").Trim().ToUpperInvariant();
            if (state != ProcessStates.Prepped && state != ProcessStates.Cooked)
            {
                return (Guid.Empty, ConstantHelper.Message.IngredientFormStateInvalid, null);
            }
            var cur = id == null ? null : _unitOfWork.IngredientRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (cur == null)
            {
                return (Guid.Empty, ConstantHelper.Message.RecordNotFoundMessage, null);
            }
            var root = cur.SourceIngredientId is { } rid ? _unitOfWork.IngredientRepository.GetSingle(x => x.Id == rid && !x.IsDeleted) : cur;
            if (root == null || root.ProcessState != ProcessStates.Raw)
            {
                return (Guid.Empty, ConstantHelper.Message.IngredientFormRootInvalid, null);
            }
            var exist = _unitOfWork.IngredientRepository.GetSingle(x => x.SourceIngredientId == root.Id && x.ProcessState == state && !x.IsDeleted);
            if (exist != null)
            {
                return (exist.Id, null, null);
            }
            var child = new Ingredient
            {
                Id = Guid.NewGuid(),
                Name = (root.Name ?? "") + ProcessStates.Suffix(state),
                ProcessState = state,
                SourceIngredientId = root.Id,
                CategoryId = root.IngredientCategoryId ?? root.CategoryId,
                IngredientCategoryId = root.IngredientCategoryId ?? root.CategoryId,
                BaseUnitId = root.BaseUnitId ?? root.BaseUomId,
                BaseUomId = root.BaseUnitId ?? root.BaseUomId,
                // Dạng con cân theo đơn vị kho – không có đơn vị mua / xuất riêng.
                PurchaseUomId = root.BaseUnitId ?? root.BaseUomId,
                IssueUomId = root.BaseUnitId ?? root.BaseUomId,
                StorageType = root.StorageType,
                StorageCondition = root.StorageCondition,
                Specification = root.Specification,
                IsExpiryManaged = root.IsExpiryManaged,
                ExpiryControl = root.ExpiryControl,
                ShelfLifeDays = root.ShelfLifeDays,
                // Lô dạng sơ chế in tem QR (LOT-TAG-1) – luôn theo lô; không QC nhận hàng (nhập nội bộ từ phiếu sơ chế).
                LotControl = true,
                QcRequired = false,
                // Hao hụt sơ chế đo ở phiếu sơ chế (R3) – định mức trên dạng sơ chế không cộng hao hụt sơ chế lần nữa.
                StandardWastePercent = null,
                RequiresPrep = false,
                CompanyId = root.CompanyId,
                Status = "Active",
                Note = "Tạo tự động từ " + (root.Code ?? root.Name) + " (SCB-1 – D-161)",
            };
            child.Code = await _documentNumberService.NextCodeAsync(DocumentKind.Ingredient);
            _unitOfWork.IngredientRepository.Add(child);
            await _unitOfWork.IngredientRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            return (child.Id, null, child.Code + " – " + child.Name);
        }
    }
}

using AppDelicare.Model.Entity;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// WH2-E15-3 (UAT-FULL-2): định lượng sai đơn vị đi thẳng vào nhu cầu mua / phiếu xuất ca (vd "Thạch cốc 100g" nhập 10.000 Hũ / 100 suất = 100 Hũ / suất;
    /// "Nem rán" 5 Cái / 100 suất). Nguyên liệu đơn vị đếm (DecimalPrecision = 0) có định lượng / suất ngoài
    /// [<c>RecipeCountUnitPerPortionMin</c>; <c>RecipeCountUnitPerPortionMax</c>] → câu cảnh báo khi gửi duyệt (không chặn – có món dùng 1 thùng / 100 suất).
    /// </summary>
    public partial class RecipeService
    {
        private async Task<List<string>> CountUnitPortionWarningsAsync(Recipe recipe)
        {
            var db = _unitOfWork.DbContext;
            decimal servings = recipe.StandardOutputQty is > 0 ? recipe.StandardOutputQty.Value : _rules.RecipeStandardServings;
            if (servings <= 0)
            {
                return [];
            }
            var rows = await (from l in db.RecipeLine.AsNoTracking()
                              join u in db.UnitMeasure.AsNoTracking() on l.UnitId equals u.Id
                              join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                              where l.RecipeId == recipe.Id && !l.IsDeleted && u.DecimalPrecision == 0 && l.Quantity > 0
                              select new { i.Name, Unit = u.Name ?? u.Code, l.Quantity }).ToListAsync();
            return [.. rows.Select(r => (r.Name, r.Unit, Per: r.Quantity / servings))
                .Where(r => r.Per < _rules.RecipeCountUnitPerPortionMin || r.Per > _rules.RecipeCountUnitPerPortionMax)
                .Select(r => $"{r.Name} {ProductionRules.NumVi(Math.Round(r.Per, 3))} {r.Unit} / suất")];
        }
    }
}

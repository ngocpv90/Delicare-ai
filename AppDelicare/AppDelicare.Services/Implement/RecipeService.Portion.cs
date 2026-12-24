using AppDelicare.Model.Helper;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// WH2-E15-3 (UAT-FULL-2): định lượng sai đơn vị đi thẳng vào nhu cầu mua / phiếu xuất ca (vd "Thạch cốc 100g" nhập 10.000 Hũ / 100 suất = 100 Hũ / suất;
    /// "Nem rán" 5 Cái / 100 suất). Nguyên liệu đơn vị đếm (DecimalPrecision = 0) có định lượng / suất ngoài
    /// [<c>RecipeCountUnitPerPortionMin</c>; <c>RecipeCountUnitPerPortionMax</c>] → câu cảnh báo khi gửi duyệt (không chặn – có món dùng 1 thùng / 100 suất).
    /// KIT3-E16-1 (UAT-FULL-3): "Sa tế 100 Lọ / 100 suất" = 1 lọ mỗi suất lọt ngưỡng trên. Đơn vị BAO GÓI (<c>RecipePackUnitCodes</c>: Lọ / Chai / Gói…)
    /// trong công thức NHIỀU dòng (gia vị, nguyên liệu phụ) mà &gt; <c>RecipePackUnitPerPortionMax</c> / suất → cảnh báo. Công thức 1 dòng
    /// (món bán nguyên đơn vị: 1 hộp sữa, 1 hũ thạch / suất) không áp luật bao gói. Cảnh báo hiện cả ở bảng giá vốn (công thức đã khóa vẫn thấy).
    /// </summary>
    public static class RecipePortionRules
    {
        public sealed record Line(Guid LineId, string? IngredientName, string? UnitCode, string? UnitName, int? DecimalPrecision, decimal Quantity);

        /// <summary>Kết quả 1 dòng bất thường: câu "Bún tươi 280 kg / suất"; <c>Blocked</c> = vượt mức chặn (chắc chắn nhầm đơn vị).</summary>
        public sealed record Finding(Guid LineId, string Message, bool Blocked)
        {
            /// <summary>MUA-01.1: ngưỡng bị vượt, vd "thường ≤ 0,2" / "thường ≥ 0,1".</summary>
            public string Limit { get; init; } = string.Empty;
            /// <summary>MUA-01.1: vượt ngưỡng TRÊN (mua thừa). Dưới ngưỡng dưới chỉ báo ở công thức, không gắn vào phiếu mua.</summary>
            public bool Over { get; init; }
            /// <summary>"Sa tế 1 lọ / suất, thường ≤ 0,2".</summary>
            public string Full => Limit.Length == 0 ? Message : Message + ", " + Limit;
        }

        /// <summary>Câu cảnh báo theo dòng (chỉ dòng bất thường): "Sa tế 1 Lọ / suất".</summary>
        public static Dictionary<Guid, string> Check(IReadOnlyList<Line> lines, decimal servings, BusinessRulesOptions rules)
            => Evaluate(lines, servings, rules).ToDictionary(f => f.LineId, f => f.Message);

        /// <summary>Chỉ các dòng vượt mức chặn (KIT4-E08-1) – dùng khi gửi duyệt / khóa công thức và ở kế hoạch mua.</summary>
        public static List<Finding> Blocking(IReadOnlyList<Line> lines, decimal servings, BusinessRulesOptions rules)
            => [.. Evaluate(lines, servings, rules).Where(f => f.Blocked)];

        /// <summary>
        /// KIT4-E08-1 (UAT-FULL-4): "Bún tươi 28.000 kg / 100 suất" (280 kg / suất – số gam bị coi là kg) không bị xét vì luật cũ chỉ xem đơn vị đếm.
        /// Đơn vị đo lường (<c>RecipeMeasureUnitPerPortionMax</c>: kg / g / lít / ml) có ngưỡng trên riêng; mọi dòng &gt; ngưỡng trên × <c>RecipePortionBlockFactor</c>
        /// → <c>Blocked</c> (đơn vị đếm / bao gói dùng <c>RecipeCountUnitPerPortionMax</c>, vì 1 hộp sữa / suất trong món combo là bình thường). PROPOSED – BA/PO CONFIRM.
        /// </summary>
        public static List<Finding> Evaluate(IReadOnlyList<Line> lines, decimal servings, BusinessRulesOptions rules)
        {
            var result = new List<Finding>();
            if (servings <= 0)
            {
                return result;
            }
            var packCodes = new HashSet<string>(rules.RecipePackUnitCodes ?? [], StringComparer.OrdinalIgnoreCase);
            var measure = new Dictionary<string, decimal>(rules.RecipeMeasureUnitPerPortionMax ?? [], StringComparer.OrdinalIgnoreCase);
            decimal factor = rules.RecipePortionBlockFactor;
            int lineCount = lines.Count(l => l.Quantity > 0);
            foreach (var l in lines.Where(l => l.Quantity > 0))
            {
                decimal per = l.Quantity / servings;
                bool warn, blocked;
                decimal upper;
                if (l.UnitCode != null && measure.TryGetValue(l.UnitCode.Trim(), out decimal max) && max > 0)
                {
                    upper = max;
                    warn = per > max;
                    blocked = factor > 0 && per > max * factor;
                }
                else if (l.DecimalPrecision == 0)
                {
                    // Bao gói (lọ, chai, gói…) dùng chung cho nhiều suất → không áp ngưỡng dưới (1 lọ / 100 suất là bình thường).
                    bool pack = l.UnitCode != null && packCodes.Contains(l.UnitCode);
                    bool countOut = (!pack && per < rules.RecipeCountUnitPerPortionMin) || per > rules.RecipeCountUnitPerPortionMax;
                    bool packOut = pack && lineCount > 1 && per > rules.RecipePackUnitPerPortionMax;
                    upper = pack && lineCount > 1 ? Math.Min(rules.RecipePackUnitPerPortionMax, rules.RecipeCountUnitPerPortionMax) : rules.RecipeCountUnitPerPortionMax;
                    warn = countOut || packOut;
                    blocked = factor > 0 && rules.RecipeCountUnitPerPortionMax > 0 && per > rules.RecipeCountUnitPerPortionMax * factor;
                }
                else
                {
                    continue;
                }
                if (warn || blocked)
                {
                    result.Add(new Finding(l.LineId, $"{l.IngredientName} {ProductionRules.NumVi(Math.Round(per, 3))} {l.UnitName ?? l.UnitCode} / suất", blocked)
                    {
                        Over = blocked || per > upper,
                        Limit = blocked || per > upper ? "thường ≤ " + ProductionRules.NumVi(upper) : "thường ≥ " + ProductionRules.NumVi(rules.RecipeCountUnitPerPortionMin),
                    });
                }
            }
            return result;
        }

        /// <summary>MUA-01: đọc dòng công thức (đơn vị + độ lẻ) để xét định lượng / suất – dùng chung cho gửi duyệt, khóa, áp dụng, tóm tắt duyệt.</summary>
        public static async Task<List<Line>> LoadAsync(AppDelicare.Data.Connection.DatabaseContext db, Guid recipeId)
            => await (from l in db.RecipeLine.AsNoTracking()
                      join u in db.UnitMeasure.AsNoTracking() on l.UnitId equals u.Id
                      join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                      where l.RecipeId == recipeId && !l.IsDeleted
                      orderby l.SortOrder, l.SequenceNo
                      select new Line(l.Id, i.Name, u.Code, u.Name, u.DecimalPrecision, l.Quantity)).ToListAsync();

        /// <summary>MUA-01.2: đầu dòng ghi chú công thức chứa lý do người gửi / người áp dụng (Recipe.Note – không thêm cột).</summary>
        public const string ReasonPrefix = "Lý do định lượng khác thường: ";

        /// <summary>Lý do định lượng gần nhất trong ghi chú công thức; không có → null.</summary>
        public static string? ReasonOf(string? note)
            => note?.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault(x => x.StartsWith(ReasonPrefix, StringComparison.Ordinal))?[ReasonPrefix.Length..];
    }

    public partial class RecipeService
    {
        private decimal ServingsOf(Recipe recipe) => recipe.StandardOutputQty is > 0 ? recipe.StandardOutputQty.Value : _rules.RecipeStandardServings;

        private async Task<Dictionary<Guid, string>> PortionWarningsAsync(Guid recipeId, decimal servings)
        {
            return RecipePortionRules.Evaluate(await RecipePortionRules.LoadAsync(_unitOfWork.DbContext, recipeId), servings, _rules).ToDictionary(f => f.LineId, f => f.Full);
        }

        public async Task AttachPortionWarningsAsync(Model.Model.RecipeCostModel? cost)
        {
            if (cost == null || cost.ListLine.Count == 0)
            {
                return;
            }
            var warn = await PortionWarningsAsync(cost.RecipeId, cost.StandardServings);
            foreach (var l in cost.ListLine)
            {
                l.PortionWarning = warn.GetValueOrDefault(l.LineId);
            }
        }

        private async Task<List<string>> CountUnitPortionWarningsAsync(Recipe recipe)
        {
            // Định mức bao bì (món BB-<buổi>) là 1 hộp / túi mỗi suất – bình thường, không áp luật định lượng món ăn.
            if (await _unitOfWork.DbContext.Dish.AsNoTracking().AnyAsync(d => d.Id == recipe.DishId && d.Code != null && d.Code.StartsWith(PackagingNormService.DishPrefix)))
            {
                return [];
            }
            return [.. RecipePortionRules.Evaluate(await RecipePortionRules.LoadAsync(_unitOfWork.DbContext, recipe.Id), ServingsOf(recipe), _rules).Select(f => f.Full)];
        }

        /// <summary>
        /// MUA-01.2: gửi duyệt / áp dụng ngay / khóa bản có dòng định lượng khác thường → bắt buộc lý do (≥ 3 ký tự); có → ghi vào ghi chú công thức cho người duyệt thấy
        /// (AuditChange tự ghi). Bản đã có lý do từ lúc gửi duyệt thì khóa không hỏi lại. Trả câu lỗi hoặc null.
        /// </summary>
        private async Task<string?> RequirePortionReasonAsync(Recipe recipe, string? reason, bool acceptEarlierReason = false)
        {
            var warn = await CountUnitPortionWarningsAsync(recipe);
            if (warn.Count == 0)
            {
                return null;
            }
            reason = reason?.Trim().ReplaceLineEndings(" ");
            if (reason is not { Length: >= 3 })
            {
                return acceptEarlierReason && RecipePortionRules.ReasonOf(recipe.Note) != null ? null
                    : string.Format(ConstantHelper.Message.RecipePortionReasonRequired, string.Join("; ", warn));
            }
            string line = RecipePortionRules.ReasonPrefix + reason;
            recipe.Note = string.IsNullOrWhiteSpace(recipe.Note) ? line : recipe.Note + "\n" + line;
            return null;
        }

        /// <summary>KIT4-E08-1: định lượng / suất vượt mức chặn → câu lỗi (chặn gửi duyệt / khóa / áp dụng); không có → null.</summary>
        private async Task<string?> PortionBlockErrorAsync(Recipe recipe)
        {
            var rows = await RecipePortionRules.LoadAsync(_unitOfWork.DbContext, recipe.Id);
            var blocked = RecipePortionRules.Blocking(rows, ServingsOf(recipe), _rules);
            return blocked.Count == 0 ? null
                : string.Format(ConstantHelper.Message.RecipePortionBlocked, string.Join("; ", blocked.Select(b => b.Message)), ProductionRules.NumVi(ServingsOf(recipe)));
        }
    }
}

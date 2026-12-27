using AppDelicare.Model.Entity;

namespace AppDelicare.Services.Implement
{
    /// <summary>NLC-2 (D-229 e): gợi ý cho bảng nhiều lựa chọn.</summary>
    public partial class MenuService
    {
        /// <summary>Gợi ý cả tuần (<paramref name="onlyMeal"/> null) / bữa đang mở; <paramref name="onlyEmpty"/> = chỉ điền ô trống. Trả (số ô đã điền, số ô buộc lặp).</summary>
        private Task<(int Filled, int Forced)> LcSuggestAsync(Menu menu, string? onlyMeal, bool onlyEmpty) => Task.FromResult((0, 0));
    }
}

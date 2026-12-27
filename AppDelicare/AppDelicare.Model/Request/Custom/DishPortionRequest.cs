using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>DLM-2 (D-230 f): xem thử / lưu định lượng 1 suất. JSON vì có danh sách dòng lồng nhau.</summary>
    public class DishPortionRequest
    {
        [Required]
        public Guid DishId { get; set; }
        /// <summary>Định lượng mới của 1 suất (gam hoặc số cái). Trống = giữ định lượng của bản đang xem.</summary>
        public decimal? Size { get; set; }
        /// <summary>Chỉ các dòng người dùng đã sửa; dòng không gửi lên co giãn theo định lượng mới.</summary>
        public List<DishPortionLineRequest> ListLine { get; set; } = [];
    }

    public class DishPortionLineRequest
    {
        [Required]
        public Guid IngredientId { get; set; }
        /// <summary>Lượng chín cho 1 suất ở định lượng <see cref="DishPortionRequest.Size"/> (g, ml hoặc số cái). Trống = theo định lượng.</summary>
        public decimal? Cooked { get; set; }
        public decimal? CookWastePercent { get; set; }
        /// <summary>Tỷ lệ nở (lần): 1–5; 0 = bỏ tỷ lệ nở, tính theo hao hụt nấu.</summary>
        public decimal? Swell { get; set; }
        public decimal? PrepWastePercent { get; set; }
    }
}

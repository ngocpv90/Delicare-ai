namespace AppDelicare.Model.Model
{
    /// <summary>DLM-7 (D-230 x): một dòng phiếu chia suất = món × định lượng 1 suất.</summary>
    public class PackingServeRowModel
    {
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        /// <summary>Định lượng 1 suất (gam hoặc số cái); null = món chưa khai định lượng.</summary>
        public decimal? Size { get; set; }
        /// <summary>"350 g", "3 cái".</summary>
        public string? SizeText { get; set; }
        /// <summary>Số suất ăn – không nhân theo định lượng.</summary>
        public decimal Meals { get; set; }
        /// <summary>Tổng thành phẩm: "70 kg", "600 cái".</summary>
        public string? TotalText { get; set; }
        /// <summary>Điểm giao xin riêng (chia trước, để riêng thùng).</summary>
        public bool Special { get; set; }
        /// <summary>Dòng chuẩn: true = mọi điểm giao, false = các điểm còn lại.</summary>
        public bool AllPoints { get; set; }
        public List<PackingServePointModel> ListPoint { get; set; } = [];
    }

    public class PackingServePointModel
    {
        public Guid OrderId { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public decimal Meals { get; set; }
        public string? TotalText { get; set; }
    }
}

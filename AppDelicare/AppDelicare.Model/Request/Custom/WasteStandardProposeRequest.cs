namespace AppDelicare.Model.Request.Custom
{
    /// <summary>SCB-4.2: đề xuất chuẩn hao hụt (nhận JSON – danh sách dòng lồng nhau).</summary>
    public sealed class WasteStandardProposeRequest
    {
        public DateTime? EffectiveFrom { get; set; }
        public string? Note { get; set; }
        public List<WasteStandardProposeLine> ListLine { get; set; } = [];
    }

    public sealed class WasteStandardProposeLine
    {
        public Guid IngredientId { get; set; }
        public Guid? SupplierId { get; set; }
        public string? StageCode { get; set; }
        public decimal StandardPercent { get; set; }
    }
}

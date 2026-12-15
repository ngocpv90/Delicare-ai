using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Model
{
    /// <summary>SX-1.3 (D-191 – mockup san-xuat › Sổ sản xuất, prod-book): tra cứu mẻ · sản lượng · hao hụt suất · lệnh SX theo khoảng ngày sản xuất (≤ 62 ngày).</summary>
    public class ProductionBookRequest
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public Guid? ShiftId { get; set; }
    }

    public class ProductionBookModel
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public List<ProductionBookShiftModel> ListShift { get; set; } = [];
        public List<ProductionBookBatchModel> ListBatch { get; set; } = [];
        public List<ProductionBookOutputModel> ListOutput { get; set; } = [];
        public List<ProductionBookWasteModel> ListWaste { get; set; } = [];
        public List<ProductionBookOrderModel> ListOrder { get; set; } = [];
    }

    public class ProductionBookShiftModel
    {
        public Guid ShiftId { get; set; }
        public string? ShiftName { get; set; }
    }

    public class ProductionBookBatchModel
    {
        public Guid Id { get; set; }
        public DateTime ProductionDate { get; set; }
        public string? BatchNumber { get; set; }
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        public decimal PlannedQuantity { get; set; }
        public decimal? ActualQuantity { get; set; }
        /// <summary>Lần đo lõi đầu / cuối (°C) – khác nhau khi có khắc phục (đun lại, đo lại).</summary>
        public decimal? FirstCoreC { get; set; }
        public decimal? LastCoreC { get; set; }
        public bool Corrected { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
    }

    public class ProductionBookOutputModel
    {
        public DateTime ProductionDate { get; set; }
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public int BatchCount { get; set; }
        public int BatchDone { get; set; }
        public decimal PlannedQuantity { get; set; }
        public decimal ActualQuantity { get; set; }
        /// <summary>Bếp đã khai dư giao kho bảo quản: thành phẩm (kg) · số dòng nguyên liệu trả.</summary>
        public decimal LeftoverCookedKg { get; set; }
        public int LeftoverReturnLines { get; set; }
    }

    public class ProductionBookWasteModel
    {
        public Guid Id { get; set; }
        public DateTime OccurredAt { get; set; }
        public string? WasteType { get; set; }
        public string? WasteTypeName { get; set; }
        public string? DishName { get; set; }
        public Guid? ProductionBatchId { get; set; }
        public string? BatchNumber { get; set; }
        public decimal? QuantityMeals { get; set; }
        public decimal? QuantityKg { get; set; }
        public string? Reason { get; set; }
        public string? RecordedByName { get; set; }
    }

    public class ProductionBookOrderModel
    {
        public Guid Id { get; set; }
        public DateTime ProductionDate { get; set; }
        public string? ProductionOrderNumber { get; set; }
        public string? DishName { get; set; }
        public string? ShiftName { get; set; }
        public decimal PlannedQuantity { get; set; }
        public decimal? ActualQuantity { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
    }
}

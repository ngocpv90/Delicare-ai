namespace AppDelicare.Model.ViewModels.Custom
{
    /// <summary>KHO-4.6 (D-187 g): dòng sổ kho kèm người ghi + số chứng từ gốc (ReferenceName) – Tồn kho › Sổ kho, trang chi tiết mặt hàng tồn › Biến động.</summary>
    public class InventoryLedgerViewModel : InventoryTransactionViewModel
    {
        public Guid? CreatedBy { get; set; }
        public string? CreatedByName { get; set; }
    }
}

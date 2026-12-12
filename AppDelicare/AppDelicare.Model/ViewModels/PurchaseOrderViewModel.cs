using System;

namespace AppDelicare.Model.ViewModels
{
	public class PurchaseOrderViewModel : BaseViewModel, IIngredientQuantityRow
	{
		/// <summary>MENU-4.7: tổng số lượng của nguyên liệu đang lọc trên chứng từ (chỉ có khi lọc IngredientId).</summary>
		public decimal? IngredientQuantity { get; set; }
		public string? IngredientUnitName { get; set; }
		/// <summary>PM-2 (D-183 b): số đã nhận của nguyên liệu đang lọc (phiếu đã ghi sổ: SL đạt + phiếu chưa ghi sổ: SL nhận) – tab Đơn mua &amp; nhận hàng ở trang Nguyên liệu.</summary>
		public decimal? IngredientReceivedQuantity { get; set; }
		public Guid SupplierId { get; set; }
		public string? SupplierName { get; set; }
		public Guid? PurchaseRequestId { get; set; }
		public string? PurchaseRequestName { get; set; }
		public string? PurchaseOrderNumber { get; set; }
		public DateTime OrderDate { get; set; }
		public DateTime? ExpectedDeliveryDate { get; set; }
		public string? Status { get; set; }
		public decimal? TotalAmount { get; set; }
		public string? Note { get; set; }
		/// <summary>SCB-3 (GAP-SCB-06): số đơn mua tuần + loại đơn (DAILY / WEEKLY / ADHOC).</summary>
		public string? WeeklyOrderNo { get; set; }
		public string? OrderKind { get; set; }
		/// <summary>GAP-COL-1: đơn gốc mà đơn này bổ sung (PurchaseOrder.SupplementOfId) + số đơn gốc.</summary>
		public Guid? SupplementOfId { get; set; }
		public string? SupplementOfNumber { get; set; }
		// T45R: cột bổ sung theo DDL 124 bảng (tools/AppDelicare.CodeGen --merge).
		public DateTime? CreatedDate { get; set; }
	}
}

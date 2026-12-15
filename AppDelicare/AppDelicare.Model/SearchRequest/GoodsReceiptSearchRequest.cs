using System;

namespace AppDelicare.Model.SearchRequest
{
	public class GoodsReceiptSearchRequest : BaseSearchRequest
	{
		/// <summary>MENU-4.7: chỉ chứng từ có dòng chứa nguyên liệu này (kèm số lượng).</summary>
		public Guid? IngredientId { get; set; }
		public Guid? PurchaseOrderId { get; set; }
		public Guid? SupplierId { get; set; }
		public string? ReceiptNumber { get; set; }
		public DateTime? ReceiptDate { get; set; }
		public Guid? WarehouseId { get; set; }
		public string? Status { get; set; }
		/// <summary>UI-3 (D-67 f3): ngày nhận từ – đến (gồm cả 2 đầu).</summary>
		public DateTime? FromReceiptDate { get; set; }
		public DateTime? ToReceiptDate { get; set; }
		/// <summary>KHO-3.6 (D-184 a): tab sổ Phiếu nhận hàng – QC | INTAKE | POSTED | CANCELLED (trống = tất cả).</summary>
		public string? Stage { get; set; }
	}
}

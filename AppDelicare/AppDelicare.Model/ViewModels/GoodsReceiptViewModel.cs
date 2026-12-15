using System;

namespace AppDelicare.Model.ViewModels
{
	public class GoodsReceiptViewModel : BaseViewModel, IIngredientQuantityRow
	{
		/// <summary>MENU-4.7: tổng số lượng của nguyên liệu đang lọc trên chứng từ (chỉ có khi lọc IngredientId).</summary>
		public decimal? IngredientQuantity { get; set; }
		public string? IngredientUnitName { get; set; }
		/// <summary>PM-2 (D-183 b): nguyên liệu đang lọc còn "Đang nhập – sơ chế" trên phiếu này (Prep FULL – lô thô còn tồn, chưa nhập kho sau sơ chế).</summary>
		public bool IngredientInIntake { get; set; }
		public Guid? PurchaseOrderId { get; set; }
		public string? PurchaseOrderName { get; set; }
		public Guid SupplierId { get; set; }
		public string? SupplierName { get; set; }
		public string? ReceiptNumber { get; set; }
		public DateTime ReceiptDate { get; set; }
		public Guid? WarehouseId { get; set; }
		public string? WarehouseName { get; set; }
		public string? Status { get; set; }
		public string? Note { get; set; }
		/// <summary>GAP-COL-1: số hóa đơn / phiếu giao NCC (GoodsReceipt.SupplierInvoiceNo).</summary>
		public string? SupplierInvoiceNo { get; set; }
		// T45R: cột bổ sung theo DDL 124 bảng (tools/AppDelicare.CodeGen --merge).
		public DateTime? CreatedDate { get; set; }
		/// <summary>KHO-3.6 (D-184 a): cột sổ Phiếu nhận hàng (uspGoodsReceipt_GetAll) – số đơn mua, mặt hàng, cân nhận, nhập kho (đơn vị chung nếu một đơn vị), Đang nhập – sơ chế.</summary>
		public string? PurchaseOrderNumber { get; set; }
		public int LineCount { get; set; }
		public string? ItemNames { get; set; }
		public decimal? ReceivedTotal { get; set; }
		public decimal? AcceptedTotal { get; set; }
		public string? UnitName { get; set; }
		public bool InIntake { get; set; }
	}
}

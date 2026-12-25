#nullable enable
namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NAP-1.5 (D-222): dấu nhận biết số đầu kỳ. Bút toán kho = RECEIPT + ReferenceType <see cref="ReferenceType"/>, ReferenceId = lần nạp
    /// (không dùng ADJUSTMENT: loại đó bị đẩy sang chứng từ "Kho khác" của kế toán). Sổ khay: ReferenceNo = <see cref="TrayReference"/>.
    /// </summary>
    public static class InventoryOpeningRules
    {
        public const string ReferenceType = "OpeningStock";
        public const string TrayPrefix = "TON-DAU-KY-";
        /// <summary>Hậu tố dòng cân sổ bếp của khay đang ở khách (không tính là một dòng của tệp).</summary>
        public const string TrayOffsetSuffix = "-CAN";

        public static string TrayReference(Guid batchId) => TrayPrefix + batchId.ToString("N");
    }
}

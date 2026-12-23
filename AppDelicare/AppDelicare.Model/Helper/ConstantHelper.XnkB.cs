namespace AppDelicare.Model.Helper
{
    /// <summary>XNK-1.3 / 1.4 (làn B – D-218 g, h, i, j): thông báo riêng của bếp nhận cả ca, xử lý lệch, hủy phiếu đã xuất.</summary>
    public partial class ConstantHelper
    {
        public static partial class Message
        {
            public static readonly string XnkBKitchenIssueNotInShift = "Phiếu xuất không thuộc ca này hoặc chưa ghi sổ – tải lại màn hình";
            public static readonly string XnkBKitchenLineInvalid = "Dòng nhận không thuộc phiếu xuất của ca – tải lại màn hình";
            public static readonly string XnkBKitchenQtyInvalid = "Số bếp nhận không được âm";
            /// <summary>{0} = số dòng lệch, {1} = ngưỡng %.</summary>
            public static readonly string XnkBKitchenDiffSuffix = " – {0} dòng lệch quá {1}%, đã báo kho xử lý";
            public static readonly string XnkBDiffNotFound = "Không tìm thấy dòng bếp nhận lệch";
            public static readonly string XnkBDiffWithinTolerance = "Dòng này lệch trong ngưỡng – chỉ ghi nhận, không cần xử lý";
            public static readonly string XnkBDiffLossNeedsShortage = "Bếp nhận nhiều hơn số kho xuất – chọn Kho xuất sai để sửa số xuất";
            /// <summary>{0} = nguyên liệu, {1} = số còn khả dụng, {2} = số cần xuất thêm.</summary>
            public static readonly string XnkBDiffWrongIssueShort = "Kho không đủ {0} để sửa số xuất (còn {1}, cần thêm {2})";
            /// <summary>{0} = nguyên liệu, {1} = số cũ, {2} = số mới, {3} = đơn vị.</summary>
            public static readonly string XnkBDiffWrongIssueDone = "Đã sửa số xuất {0}: {1} → {2} {3} (kho xuất sai) – tồn kho và giá vốn đã tính lại";
            /// <summary>{0} = nguyên liệu, {1} = số hao hụt, {2} = đơn vị.</summary>
            public static readonly string XnkBDiffLossDone = "Đã ghi hao hụt {0} {1} {2}";
            public static readonly string XnkBDiffWrongIssueReason = "Kho xuất sai – sửa theo số bếp nhận";
            public static readonly string XnkBIssueCancelled = "Đã hủy phiếu xuất – hàng về tồn, giữ chỗ lại cho ca";
        }
    }
}

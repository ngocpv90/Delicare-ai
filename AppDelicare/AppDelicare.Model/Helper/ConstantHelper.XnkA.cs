namespace AppDelicare.Model.Helper
{
    /// <summary>XNK-1.1 / 1.2 (làn A – Xuất kho): thông báo riêng của làn.</summary>
    public partial class ConstantHelper
    {
        public static partial class Message
        {
            /// <summary>{0} = số lệnh, {1} = nguyên liệu, {2} = số, {3} = đơn vị.</summary>
            public static readonly string XnkShiftNotPlaced = "Lệnh {0}: {1} {2} {3} chưa đưa được vào phiếu xuất ca (lô chưa xuất được) – hệ thống thử lại khi có hàng";
            public static readonly string XnkDecreaseNothing = "Ca này không có phiếu xuất Nháp nhiều hơn số bếp cần sau khi giảm suất";
            /// <summary>{0} = số nguyên liệu.</summary>
            public static readonly string XnkDecreaseApplied = "Đã lấy số mới cho {0} nguyên liệu – phiếu Nháp và giữ chỗ giảm theo số bếp cần";
            public static readonly string XnkDecreaseKept = "Giữ số cũ trên phiếu cho {0} nguyên liệu";
            public static readonly string XnkShiftWarehouseRequired = "Chọn kho cần ghi sổ";
        }
    }
}

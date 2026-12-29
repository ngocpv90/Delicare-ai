namespace AppDelicare.Model.Helper
{
    /// <summary>
    /// XNK-1.0 (D-218): thông báo chung của nhập kho / xuất kho theo ca – phiên điều phối khai sẵn để 4 làn không cùng sửa ConstantHelper.cs.
    /// Làn cần thêm thông báo riêng: tạo tệp <c>ConstantHelper.Xnk&lt;Làn&gt;.cs</c> (partial Message) thuộc làn mình.
    /// </summary>
    public partial class ConstantHelper
    {
        public static partial class Message
        {
            // ---------------------------------------------------------------- XNK-1 chung
            /// <summary>Dòng vết trên phiếu xuất ca khi hệ thống tự thêm (D-218 c). {0} = tên nguồn ("vừa nhập kho" / "tăng suất"), {1} = số chứng từ nguồn.</summary>
            public static readonly string XnkShiftAutoAdded = "Phiếu tự thêm {0} ({1})";
            /// <summary>Bếp nhận cả ca – người sau bấm (D-218 g). {0} = tên người đã nhận, {1} = giờ.</summary>
            public static readonly string XnkKitchenAlreadyReceived = "Ca này đã được {0} nhận lúc {1}";
            public static readonly string XnkKitchenNothingToReceive = "Ca này chưa có phiếu xuất đã ghi sổ để nhận";
            /// <summary>{0} = số phiếu, {1} = số dòng lệch phải xử lý.</summary>
            public static readonly string XnkKitchenReceived = "Đã nhận {0} phiếu xuất cho ca{1}";
            public static readonly string XnkKitchenNotReceivedYet = "Bếp chưa nhận hàng của ca này – vẫn nấu được, nhớ bấm Nhận hàng cả ca";
            public static readonly string XnkDiffResolutionInvalid = "Chọn cách xử lý: Kho xuất sai hoặc Hao hụt";
            public static readonly string XnkDiffReasonRequired = "Nhập lý do xử lý lệch";
            public static readonly string XnkDiffAlreadyResolved = "Dòng lệch này đã được xử lý";
            public static readonly string XnkIssueCancelReceived = "Bếp đã nhận phiếu này – không hủy được, trả hàng qua Giao dư";
            public static readonly string XnkIssueCancelCooked = "Mẻ đã nấu – không hủy được phiếu, trả hàng qua Giao dư";
            public static readonly string XnkNotUpgraded = "Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên.";
        }
    }
}

namespace AppDelicare.Model.Helper
{
    /// <summary>XNK-1.5 / XNK-1.6 (làn C – D-218 b, i, l, m, n): thông báo nhận hàng · sửa số nhận · tem.</summary>
    public partial class ConstantHelper
    {
        public static partial class Message
        {
            // ---------------------------------------------------------------- XNK-1.5 nhận hàng
            public static readonly string XnkKindPrep = "Cần sơ chế";
            public static readonly string XnkKindDry = "Không cần sơ chế";
            public static readonly string XnkCatalogMissingPrepped = "Danh mục khai thiếu: đánh dấu Cần sơ chế nhưng chưa có mã đã sơ chế";
            public static readonly string XnkCatalogMissingFlagPrepped = "Danh mục khai thiếu: đã có mã đã sơ chế nhưng chưa đánh dấu Cần sơ chế";
            /// <summary>{0} = tên nhóm nguyên liệu.</summary>
            public static readonly string XnkCatalogMissingFlagGroup = "Danh mục khai thiếu: nhóm {0} là hàng cần sơ chế nhưng mặt hàng chưa đánh dấu Cần sơ chế";
            /// <summary>Ghi chú lô bị giữ. {0} = câu khai thiếu.</summary>
            public static readonly string XnkCatalogLotHeld = "Chờ khai lại danh mục – chưa vào tồn dùng được ({0})";
            /// <summary>{0} = tên mặt hàng, {1} = câu khai thiếu.</summary>
            public static readonly string XnkCatalogHeldWarning = "{0}: {1} – hàng giữ lại chờ sơ chế, chưa vào tồn dùng được; đã giao việc cho người quản danh mục";
            /// <summary>Tiêu đề việc giao người quản danh mục. {0} = tên, {1} = mã.</summary>
            public static readonly string XnkCatalogTaskTitle = "Khai lại danh mục sơ chế: {0} ({1})";
            public static readonly string XnkCatalogTaskTodo = "Mở Danh mục nguyên liệu: đánh dấu Cần sơ chế và tạo mã đã sơ chế (hoặc bỏ đánh dấu nếu hàng không cần sơ chế), rồi báo Kho gỡ giữ lô";
            public static readonly string XnkCatalogTaskClose = "Danh mục đã khai đúng (cờ Cần sơ chế + mã đã sơ chế)";
            public static readonly string XnkCatalogHeldShort = "Chờ khai lại danh mục sơ chế – lô đang giữ";
            public static readonly string XnkCatalogReleaseNothing = "Không có lô nào đang giữ chờ khai lại danh mục";
            /// <summary>{0} = tên mặt hàng, {1} = câu khai thiếu.</summary>
            public static readonly string XnkCatalogStillWrong = "{0}: danh mục vẫn khai thiếu ({1}) – nhờ người quản danh mục sửa trước";
            /// <summary>{0} = số lô giao sơ chế, {1} = số lô vào tồn.</summary>
            public static readonly string XnkCatalogReleased = "Đã gỡ giữ: {0} lô giao sơ chế, {1} lô vào tồn";
            /// <summary>{0} = tên, {1} = hạn dùng, {2} = ngày nhận.</summary>
            public static readonly string XnkReceiveExpired = "{0}: hạn dùng {1} đã qua ngày nhận {2} – không nhận, để số nhận 0 và trả lại NCC";
            /// <summary>{0} = tên, {1} = hạn dùng, {2} = số ngày còn lại.</summary>
            public static readonly string XnkReceiveNearExpiry = "{0}: hạn dùng {1} – chỉ còn {2} ngày";
            /// <summary>{0} = tên, {1} = đơn vị mua, {2} = đơn vị kho.</summary>
            public static readonly string XnkReceiveNeedStockQty = "{0}: chưa khai quy đổi {1} → {2} – nhập số theo đơn vị kho ({2})";
            /// <summary>{0} = tên, {1} = đơn vị mua, {2} = đơn vị kho.</summary>
            public static readonly string XnkReceiveNoConversion = "{0}: chưa khai quy đổi {1} → {2} – sổ kho ghi theo {1}, nhờ quản trị khai quy đổi";
            public static readonly string XnkShortTopUpItem = "chờ NCC giao bù";
            public static readonly string XnkShortCloseItem = "đóng phần thiếu";
            public static readonly string XnkShortMixed = "xử lý từng món như trên";
            /// <summary>{0} = số phiếu xuất ca.</summary>
            public static readonly string XnkShiftSynced = "Phiếu xuất ca đã tự thêm hàng vừa nhập: {0}";
            /// <summary>{0} = lỗi.</summary>
            public static readonly string XnkShiftSyncFailed = "Chưa tự cập nhật được phiếu xuất ca ({0}) – kho mở Xuất cho bếp để cập nhật lại";

            // ---------------------------------------------------------------- XNK-1.6 sửa số nhận + tem
            public static readonly string XnkAdjustReasonRequired = "Nhập lý do sửa số nhận (ít nhất 3 ký tự)";
            public static readonly string XnkAdjustSame = "Số nhận mới bằng số đang ghi – không có gì để sửa";
            public static readonly string XnkAdjustNegative = "Số nhận mới không được âm";
            public static readonly string XnkAdjustNotPosted = "Phiếu nhận chưa ghi sổ – sửa số trên phiếu hoặc hủy phiếu, không dùng Sửa số nhận";
            public static readonly string XnkAdjustRejectedLine = "Dòng hàng Không đạt (đã trả NCC) – không sửa số nhận";
            /// <summary>{0} = số phiếu sơ chế.</summary>
            public static readonly string XnkAdjustPrepWeighed = "Bếp đã ghi số cân sau sơ chế (phiếu {0}) – không sửa số nhận được nữa, dùng kiểm kê";
            /// <summary>{0} = số lô.</summary>
            public static readonly string XnkAdjustLotMoved = "Lô {0} đã xuất / chuyển – không sửa số nhận được nữa, dùng kiểm kê để điều chỉnh";
            /// <summary>{0} = số còn tồn của lô, {1} = đơn vị.</summary>
            public static readonly string XnkAdjustBelowStock = "Lô chỉ còn {0} {1} trong kho – không giảm số nhận quá số còn tồn, dùng kiểm kê";
            /// <summary>{0} = số đối chiếu / lý do khóa.</summary>
            public static readonly string XnkAdjustSupplierLocked = "Phiếu nhận đã chuyển chứng từ kế toán (MISA) lúc {0} – công nợ NCC đã chốt theo số cũ, không sửa số nhận; báo kế toán hủy chứng từ trước";
            /// <summary>{0} = tên, {1} = số cũ, {2} = số mới, {3} = đơn vị.</summary>
            public static readonly string XnkAdjusted = "Đã sửa số nhận {0}: {1} → {2} {3}";
            /// <summary>Nội dung bút toán điều chỉnh. {0} = số phiếu, {1} = số cũ, {2} = số mới, {3} = lý do.</summary>
            public static readonly string XnkAdjustLedgerNote = "Sửa số nhận phiếu {0}: {1} → {2} – {3}";
            public static readonly string XnkLabelConfirmEmpty = "Chọn lô và số tem đã in";
            /// <summary>{0} = số tem, {1} = số lô.</summary>
            public static readonly string XnkLabelConfirmed = "Đã ghi đã in {0} tem cho {1} lô";
        }
    }
}

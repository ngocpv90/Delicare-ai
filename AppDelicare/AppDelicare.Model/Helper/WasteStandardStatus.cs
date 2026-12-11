namespace AppDelicare.Model.Helper
{
    /// <summary>
    /// SCB-4.2 (D-161 j, GAP-SCB-05): chuẩn hao hụt được duyệt (bảng WasteStandard). Bảng không có cột trạng thái – đề xuất nằm trong ApprovalRequest
    /// <c>WASTE_STANDARD</c> (BusinessId = khóa nối, nội dung ở PayloadJson.proposal); lãnh đạo duyệt → ghi dòng WasteStandard (ApprovedBy / ApprovedAt),
    /// đóng chuẩn cũ cùng khóa bằng EffectiveTo. Không sửa / xóa chuẩn tay.
    /// </summary>
    public static class WasteStandardStatus
    {
        public const string BusinessType = "WASTE_STANDARD";
        /// <summary>Mục quyền duyệt <c>#/wf-inbox?type=dash-waste-std</c> "Phê duyệt › Chuẩn hao hụt" (mặc định COO, CEO).</summary>
        public const string ScreenId = "dash-waste-std";
        /// <summary>Khâu: sơ chế (thô → sau sơ chế) · giao A → B (phiếu giao NCC → cân nhận).</summary>
        public const string Prep = "PREP", Delivery = "DELIVERY";
        /// <summary>SCB-2.4b (D-162 g): rã đông C → D (bếp cân nhận → sau rã đông). Chỉ để xem / cảnh báo – không có chuẩn duyệt (CHECK bảng WasteStandard chỉ PREP / DELIVERY; GAP-SCB-11).</summary>
        public const string Thaw = "THAW";

        public static string StageName(string? stage) => stage == Delivery ? "Giao" : stage == Thaw ? "Rã đông" : "Sơ chế";
    }
}

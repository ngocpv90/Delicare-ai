namespace AppDelicare.Model.Helper
{
    /// <summary>DLM (D-230 k): loại yêu cầu riêng của khách – <c>MealSpecialRequest.RequestType</c>.</summary>
    public static class MealSpecialRequestType
    {
        /// <summary>Đổi định lượng một món (gam hoặc cái mỗi suất).</summary>
        public const string Portion = "PORTION";
        /// <summary>Đổi menu của một bữa (phiên 1 thực hiện qua IMealMenuChangeExecutor).</summary>
        public const string Menu = "MENU";

        public static string Label(string? type) => type switch { Portion => "Đổi định lượng", Menu => "Đổi menu", _ => "Yêu cầu riêng" };
    }

    /// <summary>DLM (D-230 n, p): trạng thái yêu cầu riêng. Chỉ <see cref="Approved"/> được tính vào nguyên liệu và phiếu chia suất.</summary>
    public static class MealSpecialRequestStatus
    {
        public const string Pending = "PENDING";
        public const string Approved = "APPROVED";
        public const string Rejected = "REJECTED";
        public const string Withdrawn = "WITHDRAWN";
        public const string Expired = "EXPIRED";
        /// <summary>Đã thay bằng yêu cầu gửi sau (sửa yêu cầu = ghi dòng mới, giữ dòng cũ để tra lại).</summary>
        public const string Superseded = "SUPERSEDED";

        public static string Label(string? status) => status switch
        {
            Pending => "Chờ TGĐ duyệt", Approved => "TGĐ đã duyệt", Rejected => "TGĐ không duyệt", Withdrawn => "Đã bỏ", Expired => "Hết hạn", Superseded => "Đã sửa thành yêu cầu mới", _ => "Không rõ",
        };
    }
}

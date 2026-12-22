namespace AppDelicare.Model.Helper
{
    /// <summary>GV-2 (D-213 b): trạng thái kế hoạch giao vận tuần – Nháp → Chờ duyệt → (Trả lại) / Đã duyệt → Đã công bố.</summary>
    public static class DeliveryPlanStatus
    {
        public const string Draft = "DRAFT";
        public const string Pending = "PENDING";
        public const string Returned = "RETURNED";
        public const string Approved = "APPROVED";
        public const string Published = "PUBLISHED";

        /// <summary>ApprovalRequest.BusinessType; quyền duyệt = mục <c>#/wf-inbox?type=log-plan</c> (COO – Seeds.Menu5).</summary>
        public const string BusinessType = "DELIVERY_PLAN";
        public const string Screen = "log-plan";

        /// <summary>Vehicle.VehicleType của xe ngoài (thuê theo ngày × ca – D-213 p).</summary>
        public const string ExternalVehicleType = "EXTERNAL";

        public static string Label(string? status) => status switch
        {
            Draft => "Nháp",
            Pending => "Chờ duyệt",
            Returned => "Trả lại",
            Approved => "Đã duyệt",
            Published => "Đã công bố",
            _ => "Chưa lập",
        };

        /// <summary>Thứ Hai của tuần chứa ngày.</summary>
        public static DateTime WeekOf(DateTime date) => date.Date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
    }
}

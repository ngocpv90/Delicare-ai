namespace AppDelicare.Model.Model
{
    /// <summary>ATT-QR-1 (D-158): trạm + mã QR chấm công (lần in, ngày đổi mã).</summary>
    public class AttendanceQrStationModel
    {
        public Guid Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public string? AreaName { get; set; }
        /// <summary>Có tọa độ → in được mã.</summary>
        public bool HasGps { get; set; }
        public decimal? RadiusMeters { get; set; }
        /// <summary>Lần in hiện tại (1 = chưa đổi mã).</summary>
        public int Version { get; set; }
        /// <summary>Lần "In lại mã mới" gần nhất.</summary>
        public DateTime? RotatedAt { get; set; }
    }

    public class AttendanceQrPrintRequest
    {
        public List<Guid>? Ids { get; set; }
        /// <summary>Địa chỉ web trình duyệt đang mở – dùng khi chưa cấu hình BusinessRules:Hr:AttendanceQrBaseUrl.</summary>
        public string? BaseUrl { get; set; }
    }

    /// <summary>ATT-QR-1 (D-158 c, e): trang /cc công khai – trạm + link bot Vận hành (null = chưa cấu hình bot).</summary>
    public class AttendanceQrPublicModel
    {
        public string? StationCode { get; set; }
        public string? StationName { get; set; }
        public string? AreaName { get; set; }
        public string? BotLink { get; set; }
    }

    /// <summary>ATT-QR-1 (D-158 c, d): kết quả quét QR – trạm, người, việc dự kiến (Vào / Ra ca).</summary>
    public class AttendanceQrResolveModel
    {
        public string? StationCode { get; set; }
        public string? StationName { get; set; }
        public string? AreaName { get; set; }
        public bool StationHasGps { get; set; }
        public decimal? RadiusMeters { get; set; }
        /// <summary>Tọa độ trạm (không phải dữ liệu cá nhân) – trang chấm công tự tính "Trong / Ngoài khu vực · x m".</summary>
        public decimal? StationLatitude { get; set; }
        public decimal? StationLongitude { get; set; }
        public Guid? EmployeeId { get; set; }
        public string? EmployeeName { get; set; }
        public string? EmployeeCode { get; set; }
        public string? PositionName { get; set; }
        /// <summary>checkIn | checkOut | null (không có ca phù hợp).</summary>
        public string? NextAction { get; set; }
        public string? ShiftCode { get; set; }
        public string? ShiftName { get; set; }
        public DateTime? PlannedStart { get; set; }
        public DateTime? PlannedEnd { get; set; }
        /// <summary>Lý do không có việc (không có ca, chưa gắn nhân viên…).</summary>
        public string? Message { get; set; }
    }
}

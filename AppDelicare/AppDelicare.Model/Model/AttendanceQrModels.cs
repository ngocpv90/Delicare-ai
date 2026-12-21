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
        // ORG-LOC-1 (D-159 d): tab Địa điểm chấm công – đơn vị, tọa độ (Xem bản đồ / sơ đồ bán kính), trạng thái.
        public Guid? OrganizationUnitId { get; set; }
        public string? OrganizationUnitName { get; set; }
        public Guid? CompanyId { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        /// <summary>Bán kính đã khai (null = dùng mặc định Hr:DefaultRadiusMeters).</summary>
        public decimal? RadiusSet { get; set; }
        public string? Status { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>
    /// ORG-LOC-1 (D-159 d, e): thêm / sửa Điểm chấm công (KitchenWorkstation loại ATTENDANCE) + đặt vị trí.
    /// Tọa độ trống khi sửa = giữ vị trí cũ. Nguồn vị trí: DEVICE (định vị trình duyệt, kèm sai số ± m – > 50 m bị chặn) · PASTE (dán tọa độ / link Google Maps).
    /// </summary>
    public class AttendancePointSaveRequest
    {
        public Guid? Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public Guid? OrganizationUnitId { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public decimal? RadiusMeters { get; set; }
        public string? LocationSource { get; set; }
        public decimal? AccuracyMeters { get; set; }
        public string? Status { get; set; }
        public string? Note { get; set; }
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

namespace AppDelicare.Model.Model
{
    /// <summary>PWA-1: điểm chấm công gần vị trí hiện tại nhất (AttendanceEvent/GetNearest).</summary>
    public class AttendanceNearestModel
    {
        /// <summary>Đã khai báo ít nhất một điểm có tọa độ trên quản trị.</summary>
        public bool HasPoint { get; set; }
        public string? StationCode { get; set; }
        public string? StationName { get; set; }
        public string? AreaName { get; set; }
        public decimal? DistanceMeters { get; set; }
        public decimal? RadiusMeters { get; set; }
        public bool Inside { get; set; }
        /// <summary>Hr:RejectOutsideRadius – ngoài bán kính thì máy chủ từ chối (true) hay vẫn ghi chờ quản lý xác nhận (false).</summary>
        public bool RejectOutside { get; set; }
        /// <summary>ATT-PHOTO-1: Hr:RequireCheckPhoto – tự chấm bằng vị trí phải kèm ảnh chụp tại chỗ.</summary>
        public bool RequirePhoto { get; set; }
    }
}

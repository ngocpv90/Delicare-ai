namespace AppDelicare.Model.Model
{
    // XNK-1.0 (D-218 g, h, i) – hợp đồng làn B (Bếp nhận) ↔ làn A (kho-work.js) ↔ làn D (chứng từ). Làn B sở hữu tệp này (được thêm trường, không đổi tên / bỏ trường).

    /// <summary>Cách kho xử lý dòng bếp nhận lệch &gt; ngưỡng (D-218 h).</summary>
    public static class KitchenDiffResolution
    {
        /// <summary>Kho xuất sai – sửa số xuất bằng bút toán điều chỉnh (tồn, giá vốn đổi theo).</summary>
        public const string WrongIssue = "WRONG_ISSUE";
        /// <summary>Hao hụt – ghi nhận hao hụt, lý do bắt buộc.</summary>
        public const string Loss = "LOSS";

        public static string Label(string? code) => code switch { WrongIssue => "Kho xuất sai", Loss => "Hao hụt", _ => "Chưa xử lý" };
    }

    /// <summary>Người làm một bước (D-218 i) – tự lấy theo tài khoản; trống = phiếu cũ không có dữ liệu (giao diện hiện "–").</summary>
    public sealed class XnkActorModel
    {
        public Guid? UserId { get; set; }
        public string? FullName { get; set; }
        /// <summary>Tên vai trò (nhóm người dùng) – tiếng Việt.</summary>
        public string? RoleName { get; set; }
        public DateTime? Date { get; set; }
    }

    /// <summary>Một ca của ngày ở màn Bếp hôm nay – khối "Nhận hàng cả ca" (GET MaterialIssue/GetKitchenShifts).</summary>
    public sealed class KitchenShiftReceiveModel
    {
        public DateTime Date { get; set; }
        public string? ShiftCode { get; set; }
        public string? ShiftName { get; set; }
        /// <summary>Có phiếu đã ghi sổ chưa nhận → hiện nút "Nhận hàng cả ca".</summary>
        public bool CanReceive { get; set; }
        /// <summary>Mọi phiếu đã ghi sổ của ca đã được nhận.</summary>
        public bool AllReceived { get; set; }
        public decimal TolerancePercent { get; set; }
        /// <summary>Phiếu chờ nhận (đã ghi sổ, KitchenReceivedDate trống) – lần nhận này.</summary>
        public List<KitchenShiftIssueModel> ListPending { get; set; } = [];
        /// <summary>Phiếu đã nhận (xem lại, có người nhận).</summary>
        public List<KitchenShiftIssueModel> ListReceived { get; set; } = [];
    }

    public sealed class KitchenShiftIssueModel
    {
        public Guid MaterialIssueId { get; set; }
        public string? IssueNumber { get; set; }
        /// <summary>SHIFT / EXTRA … – nhãn tiếng Việt ở <see cref="IssueKindName"/>.</summary>
        public string? IssueKind { get; set; }
        public string? IssueKindName { get; set; }
        public string? WarehouseName { get; set; }
        /// <summary>XNK-1.3: phiếu xuất thêm / phiếu riêng của mẻ – số mẻ (phiếu theo ca: trống).</summary>
        public string? BatchNumber { get; set; }
        public XnkActorModel? IssuedBy { get; set; }
        public XnkActorModel? KitchenReceivedBy { get; set; }
        public List<KitchenShiftLineModel> ListLine { get; set; } = [];
    }

    public sealed class KitchenShiftLineModel
    {
        public Guid MaterialIssueLineId { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        public string? LotNumber { get; set; }
        /// <summary>Số kho xuất (điền sẵn ô Bếp nhận).</summary>
        public decimal IssuedQuantity { get; set; }
        /// <summary>Số bếp nhận (MaterialIssueLine.ReceivedQuantity) – trống khi chưa nhận.</summary>
        public decimal? ReceivedQuantity { get; set; }
        public decimal? DifferencePercent { get; set; }
        public bool OverTolerance { get; set; }
        /// <summary>Hàng đông lạnh – phần rã đông giữ ở bước Nấu (D-218 g).</summary>
        public bool IsFrozen { get; set; }
    }

    /// <summary>POST MaterialIssue/KitchenReceiveShift ([FromBody] – danh sách dòng lồng nhau).</summary>
    public sealed class KitchenShiftReceiveRequest
    {
        public DateTime Date { get; set; }
        public string? ShiftCode { get; set; }
        /// <summary>Các phiếu người dùng đang thấy (chống nhận nhầm phiếu mới xuất sau khi mở màn; người sau bấm → báo đã nhận).</summary>
        public List<Guid> ListMaterialIssueId { get; set; } = [];
        /// <summary>Chỉ các dòng sửa khác số kho xuất; dòng không gửi = nhận đúng số kho xuất.</summary>
        public List<KitchenShiftReceiveLineRequest> ListLine { get; set; } = [];
    }

    public sealed class KitchenShiftReceiveLineRequest
    {
        public Guid MaterialIssueLineId { get; set; }
        public decimal ReceivedQuantity { get; set; }
    }

    public sealed class KitchenShiftReceiveResultModel
    {
        public int IssueCount { get; set; }
        public int LineCount { get; set; }
        /// <summary>Dòng lệch &gt; ngưỡng – đã báo kho xử lý.</summary>
        public List<KitchenIssueDiffModel> ListDiff { get; set; } = [];
        /// <summary>Dòng lệch trong ngưỡng – chỉ ghi nhận (D-218 h).</summary>
        public int SmallDiffCount { get; set; }
    }

    /// <summary>Dòng bếp nhận lệch (khối "Bếp nhận lệch" ở màn kho – GET MaterialIssue/GetKitchenDiffs).</summary>
    public sealed class KitchenIssueDiffModel
    {
        public Guid MaterialIssueLineId { get; set; }
        public Guid MaterialIssueId { get; set; }
        public string? IssueNumber { get; set; }
        public DateTime? Date { get; set; }
        public string? ShiftCode { get; set; }
        public string? ShiftName { get; set; }
        public string? WarehouseName { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        public decimal IssuedQuantity { get; set; }
        public decimal ReceivedQuantity { get; set; }
        /// <summary>Nhận − xuất (âm = bếp nhận thiếu).</summary>
        public decimal DifferenceQuantity { get; set; }
        public decimal DifferencePercent { get; set; }
        /// <summary>&gt; ngưỡng → bắt buộc xử lý.</summary>
        public bool MustResolve { get; set; }
        /// <summary><see cref="KitchenDiffResolution"/>; trống = chưa xử lý.</summary>
        public string? Resolution { get; set; }
        public string? ResolutionName { get; set; }
        public string? Reason { get; set; }
        public XnkActorModel? IssuedBy { get; set; }
        public XnkActorModel? KitchenReceivedBy { get; set; }
        public XnkActorModel? ResolvedBy { get; set; }
    }

    /// <summary>POST MaterialIssue/ResolveKitchenDiff ([FromForm]).</summary>
    public sealed class KitchenIssueDiffResolveRequest
    {
        public Guid MaterialIssueLineId { get; set; }
        /// <summary><see cref="KitchenDiffResolution.WrongIssue"/> / <see cref="KitchenDiffResolution.Loss"/>.</summary>
        public string? Resolution { get; set; }
        public string? Reason { get; set; }
    }
}

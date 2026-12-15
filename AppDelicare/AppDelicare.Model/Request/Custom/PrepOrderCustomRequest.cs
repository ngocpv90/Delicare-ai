using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>SCB-1.4: số cân sau sơ chế của 1 dòng (đo đối chứng – sơ chế riêng từng NCC / lô).</summary>
    public class PrepOrderLineOutputRequest
    {
        [Required]
        public Guid Id { get; set; }
        public decimal? OutputQuantity { get; set; }
    }

    /// <summary>
    /// SCB-1.4 (D-161 c): ghi số cân sau sơ chế (SetOutput) / nhập kho (Post) – JSON vì có danh sách dòng khi đo đối chứng. Không đo đối chứng: chỉ gửi
    /// <see cref="OutputQuantity"/> – máy chủ chia cho từng NCC theo tỷ lệ khối lượng (R4). Đo đối chứng: gửi số từng dòng, tổng = tổng các dòng.
    /// </summary>
    public class PrepOrderOutputRequest
    {
        [Required]
        public Guid Id { get; set; }
        public decimal? OutputQuantity { get; set; }
        public bool IsControl { get; set; }
        public string? ControlNote { get; set; }
        /// <summary>D-162 b: ngày đo đối chứng mà không cân riêng từng NCC → bắt buộc lý do.</summary>
        public string? SkipControlReason { get; set; }
        public List<PrepOrderLineOutputRequest> ListLine { get; set; } = [];
        /// <summary>KHO-3 (D-182 g): Nhân viên kho cân kiểm khi hao hụt lệch – số kiểm thay số cân sau (số cũ ở nhật ký), báo Trưởng kho.</summary>
        public decimal? CheckOutputQuantity { get; set; }
    }

    /// <summary>KHO-3 (D-182 g): Nhập kho nhiều phiếu sơ chế một lần – phiếu cần cân kiểm / tự cân bị bỏ qua, báo lại.</summary>
    public class PrepOrderPostManyRequest
    {
        public List<Guid> ListId { get; set; } = [];
    }

    /// <summary>KHO-3 (D-182 f): Tổ sơ chế tách hàng lỗi khỏi 1 dòng phiếu sơ chế – phần lỗi ở lại lô nhận → sự cố NCC + trả NCC, không tính hao hụt.</summary>
    public class PrepOrderSplitDefectRequest
    {
        [Required]
        public Guid Id { get; set; }
        [Required]
        public Guid PrepOrderLineId { get; set; }
        public decimal DefectQuantity { get; set; }
        public string? Reason { get; set; }
    }

    /// <summary>D-162 e: quét tem lô thô (LOT-TAG-1) để giao sơ chế – thêm vào phiếu Nháp hôm nay của nguyên liệu (cùng kho) hoặc lập phiếu mới (form).</summary>
    public class PrepOrderScanLotRequest
    {
        [Required]
        public string Code { get; set; } = string.Empty;
        /// <summary>Kho giao (trống = kho đang chứa lô; lô ở nhiều kho → kho nhiều tồn nhất).</summary>
        public Guid? WarehouseId { get; set; }
        /// <summary>Số giao (trống / 0 = toàn bộ tồn của lô ở kho).</summary>
        public decimal InputQuantity { get; set; }
    }

    /// <summary>SCB-1.4: thêm lô thô vào phiếu sơ chế Nháp (form) – lô cùng nguyên liệu, còn tồn ở kho của phiếu.</summary>
    public class PrepOrderAddLineRequest
    {
        [Required]
        public Guid Id { get; set; }
        [Required]
        public Guid LotId { get; set; }
        public decimal InputQuantity { get; set; }
    }

    /// <summary>SCB-1.4: bỏ 1 dòng khỏi phiếu sơ chế Nháp (form).</summary>
    public class PrepOrderRemoveLineRequest
    {
        [Required]
        public Guid Id { get; set; }
        [Required]
        public Guid LineId { get; set; }
    }

    /// <summary>SCB-1.4: hủy phiếu sơ chế Nháp (form) – lý do bắt buộc.</summary>
    public class PrepOrderCancelRequest
    {
        [Required]
        public Guid Id { get; set; }
        public string? Reason { get; set; }
    }

    /// <summary>SCB-1.4: danh sách phiếu sơ chế (lọc kho / nguyên liệu / trạng thái / khoảng ngày).</summary>
    public class PrepOrderListRequest : AppDelicare.Model.SearchRequest.PrepOrderSearchRequest
    {
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }
}

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>ORD-OPT-1.4: lưới tuần (GET) – khách, điểm giao, ngày bất kỳ trong tuần (quy về thứ Hai).</summary>
    public class OrderWeekRequest
    {
        [Required]
        public Guid CustomerId { get; set; }
        [Required]
        public Guid DeliveryLocationId { get; set; }
        [Required]
        public DateTime WeekStart { get; set; }
        /// <summary>YCD-1 (D-230 l): lý do khi lấy menu riêng tuần trước thành yêu cầu chờ duyệt (trống = "Như tuần trước").</summary>
        public string? Reason { get; set; }
    }

    /// <summary>
    /// ORD-OPT-1.4 (D-74 g): lưu nháp / xác nhận cả tuần – mỗi ngày 1 đơn cho điểm giao. Gửi JSON.
    /// Ngày đã chốt / đang sản xuất / chờ duyệt bị bỏ qua và báo lại. <see cref="Confirm"/> = true → đơn chuyển Đã xác nhận.
    /// </summary>
    public class OrderWeekSaveRequest
    {
        [Required]
        public Guid CustomerId { get; set; }
        [Required]
        public Guid DeliveryLocationId { get; set; }
        [Required]
        public DateTime WeekStart { get; set; }
        public bool Confirm { get; set; }
        /// <summary>FIX-E2E-1.4 (#51): bắt buộc khi xác nhận mà cả tuần 0 suất – mã ReferenceLists:OrderZeroWeekReason.</summary>
        [MaxLength(30)]
        public string? ZeroReasonCode { get; set; }
        [MaxLength(1000)]
        public string? Note { get; set; }
        public List<OrderWeekCellRequest> ListCell { get; set; } = [];
        /// <summary>DKT-3.1b (D-211 l, m): sửa tại ô màn tuần – số cả bữa của (ngày, suất hợp đồng); trong bữa giữ menu thêm, Mặc định bù (D-207 f). Không chia sang bữa khác.</summary>
        public List<OrderWeekMealTotalRequest> ListMealTotal { get; set; } = [];
        /// <summary>KHT-FIX-3 (D-232 b, d, f): chia suất một bữa của một ngày cho các lựa chọn (đủ mọi lựa chọn đang có suất). Mọi ô của một lần lưu: được hết hoặc không đổi gì.</summary>
        public List<OrderWeekMealSplitRequest> ListSplit { get; set; } = [];
        /// <summary>YCD-1 (D-230 s): có lý do → phần suất ở menu phải Tổng giám đốc duyệt được nhận vào menu chính và gửi thành yêu cầu chờ duyệt
        /// (phiếu Excel của khách). Trống → ô đó bị chặn, báo dùng Đổi menu.</summary>
        public string? MenuRequestReason { get; set; }
    }

    /// <summary>KHT-FIX-3 (YCD dòng 16): chép số tuần gần nhất cho nhiều điểm giao (giao diện gửi từng nhóm).</summary>
    public class OrderWeekCopyRequest
    {
        [Required]
        public DateTime WeekStart { get; set; }
        [Required, MinLength(1), MaxLength(20)]
        public List<Guid> ListDeliveryLocationId { get; set; } = [];
        public Guid? BranchId { get; set; }
    }

    public class OrderWeekMealTotalRequest
    {
        [Required]
        public DateTime MealDate { get; set; }
        [Required]
        public Guid ContractMealId { get; set; }
        public decimal Quantity { get; set; }
        /// <summary>D-232: số từng lựa chọn người dùng đang thấy – khác số đang lưu (người khác vừa sửa) thì không ghi đè. Trống = không kiểm (bot, API cũ).</summary>
        public List<OrderWeekSplitOptionRequest>? ListSeen { get; set; }
    }

    public class OrderWeekSplitOptionRequest
    {
        [Range(1, 9)]
        public int OptionNo { get; set; }
        public decimal Quantity { get; set; }
    }

    public class OrderWeekMealSplitRequest
    {
        [Required]
        public DateTime MealDate { get; set; }
        [Required]
        public Guid ContractMealId { get; set; }
        /// <summary>Tổng suất của bữa – phải bằng tổng các lựa chọn.</summary>
        public decimal Total { get; set; }
        public List<OrderWeekSplitOptionRequest> ListOption { get; set; } = [];
        public List<OrderWeekSplitOptionRequest>? ListSeen { get; set; }
        /// <summary>Hoàn tác: trả lại cả số tổng cũ; bình thường chia suất không được đổi tổng.</summary>
        public bool Undo { get; set; }
    }

    public class OrderWeekCellRequest
    {
        [Required]
        public DateTime MealDate { get; set; }
        [Required]
        public Guid ContractMealId { get; set; }
        public Guid? ShiftId { get; set; }
        [Range(1, 9)]
        public int? MenuOptionNo { get; set; }
        public decimal Quantity { get; set; }
    }

    /// <summary>
    /// MENU-SET-3 (D-207 f, g): thêm menu cho điểm giao (<see cref="SetId"/> = menu trong Danh sách menu) hoặc sửa số menu thêm đã có (<see cref="MenuOptionNo"/> ≥ 2).
    /// Suất chuyển từ / về hàng Mặc định – tổng bữa không đổi; về 0 → bỏ lựa chọn.
    /// </summary>
    public class OrderWeekSetRequest
    {
        [Required]
        public Guid CustomerId { get; set; }
        [Required]
        public Guid DeliveryLocationId { get; set; }
        [Required]
        public DateTime MealDate { get; set; }
        [Required]
        public Guid ContractMealId { get; set; }
        public Guid? ShiftId { get; set; }
        public Guid? SetId { get; set; }
        [Range(2, 9)]
        public int? MenuOptionNo { get; set; }
        public decimal Quantity { get; set; }
        /// <summary>YCD-1 (D-230 k): lý do khi thêm menu phải Tổng giám đốc duyệt.</summary>
        public string? Reason { get; set; }
    }

    /// <summary>ORD-OPT-1.5: tải phiếu đăng ký (Excel) lên – đọc vào lưới, chưa lưu.</summary>
    public class OrderWeekSlipImportRequest
    {
        [Required]
        public Guid CustomerId { get; set; }
        [Required]
        public Guid DeliveryLocationId { get; set; }
        [Required]
        public DateTime WeekStart { get; set; }
        [Required]
        public IFormFile? File { get; set; }
    }
}

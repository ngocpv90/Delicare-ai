namespace AppDelicare.Model.Model
{
    // XNK-1.7 (D-218 i) – làn D: người làm từng bước trên phiếu nhận hàng / phiếu xuất kho (danh sách, chi tiết, bản in).
    // Lấy theo dữ liệu sẵn có: CreatedBy của chứng từ, bút toán kho (InventoryTransaction), nhật ký AuditChange, PrepOrder.PostedBy,
    // 2 cột GAP-XNK-01 (MaterialIssue.KitchenReceivedBy / KitchenReceivedDate). Không có dữ liệu → Actor = null (giao diện / bản in hiện "–", không đoán).

    /// <summary>Mã bước có người làm (D-218 i).</summary>
    public static class XnkActorStep
    {
        // Phiếu xuất kho
        public const string Created = "CREATED";
        public const string Issued = "ISSUED";
        public const string KitchenReceived = "KITCHEN_RECEIVED";
        public const string Cancelled = "CANCELLED";
        // Phiếu nhận hàng
        public const string Received = "RECEIVED";
        public const string QuantityEdited = "QTY_EDITED";
        public const string PrepWeighed = "PREP_WEIGHED";
        public const string Stocked = "STOCKED";
        public const string PrepStocked = "PREP_STOCKED";

        public static string Label(string? code) => code switch
        {
            Created => "Lập phiếu",
            Issued => "Người xuất",
            KitchenReceived => "Bếp nhận",
            Cancelled => "Hủy phiếu",
            Received => "Nhận hàng từ NCC",
            QuantityEdited => "Sửa số nhận",
            PrepWeighed => "Cân sau sơ chế",
            Stocked => "Nhập kho",
            PrepStocked => "Nhập kho sau sơ chế",
            _ => code ?? string.Empty,
        };
    }

    /// <summary>Một bước có người làm: tên bước + người (tên, vai trò, giờ) – Actor null = chưa làm / phiếu cũ không có dữ liệu.</summary>
    public sealed class XnkActorStepModel
    {
        public string Step { get; set; } = string.Empty;
        public string StepName { get; set; } = string.Empty;
        public XnkActorModel? Actor { get; set; }
        /// <summary>Ghi chú ngắn (vd. "2 lần sửa", "3 phiếu sơ chế").</summary>
        public string? Note { get; set; }
    }

    /// <summary>Người làm của một chứng từ ở danh sách (GET MaterialIssue/GetActorList, GoodsReceipt/GetActorList).</summary>
    public sealed class XnkDocActorSummaryModel
    {
        public Guid Id { get; set; }
        public List<XnkActorStepModel> ListStep { get; set; } = [];
    }

    public partial class MaterialIssueDetailModel
    {
        /// <summary>XNK-1.7: Lập phiếu · Người xuất · Bếp nhận (· Hủy phiếu) – chỉ có ở GetDetail / bản in.</summary>
        public List<XnkActorStepModel> ListActorStep { get; set; } = [];
    }

    public partial class MaterialIssueLineDetailModel
    {
        /// <summary>XNK-1.7: số bếp nhận (MaterialIssueLine.ReceivedQuantity) – trống = bếp chưa nhận / phiếu cũ.</summary>
        public decimal? KitchenReceivedQuantity { get; set; }
    }

    public partial class GoodsReceiptDetailModel
    {
        /// <summary>XNK-1.7: Nhận hàng từ NCC · Sửa số nhận · Cân sau sơ chế · Nhập kho · Nhập kho sau sơ chế – chỉ có ở GetDetail / GetOverview / bản in.</summary>
        public List<XnkActorStepModel> ListActorStep { get; set; } = [];
    }

    public partial class GoodsReceiptLineDetailModel
    {
        /// <summary>XNK-1.7: lần sửa số nhận gần nhất (người, giờ) – null = chưa sửa.</summary>
        public XnkActorModel? QuantityEditedBy { get; set; }
        /// <summary>XNK-1.7: số cũ → số mới của lần sửa gần nhất (vd. "12 → 11,5"), kèm số lần sửa.</summary>
        public string? QuantityEditNote { get; set; }
        /// <summary>XNK-1.7: người ghi số cân sau sơ chế (phiếu sơ chế của dòng).</summary>
        public XnkActorModel? PrepWeighedBy { get; set; }
        /// <summary>XNK-1.7: người bấm Nhập kho sau sơ chế (PrepOrder.PostedBy / PostedAt).</summary>
        public XnkActorModel? PrepStockedBy { get; set; }
    }
}

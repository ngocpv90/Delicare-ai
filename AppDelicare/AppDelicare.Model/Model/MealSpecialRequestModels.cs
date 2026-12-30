namespace AppDelicare.Model.Model
{
    /// <summary>DLM-6 (D-230 n): một thẻ yêu cầu riêng = một khách × tuần × tình trạng; nhiều điểm giao xin giống nhau nằm chung một dòng.</summary>
    public class MealSpecialRequestCardModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public DateTime WeekStart { get; set; }
        public string? Status { get; set; }
        public string? StatusLabel { get; set; }
        public Guid? SentBy { get; set; }
        public string? SentByName { get; set; }
        public DateTime? SentAt { get; set; }
        /// <summary>Hạn duyệt sớm nhất trong thẻ (20:00 hôm trước ngày giao).</summary>
        public DateTime Deadline { get; set; }
        /// <summary>Số tuần liên tiếp khách xin riêng, tính cả tuần này.</summary>
        public int WeeksInRow { get; set; }
        /// <summary>Số suất có yêu cầu (cộng theo ngày × bữa × điểm giao, không nhân theo món).</summary>
        public decimal Meals { get; set; }
        /// <summary>Chi phí nguyên liệu thêm của cả thẻ (âm = giảm). Giá bán không đổi.</summary>
        public decimal ExtraCost { get; set; }
        /// <summary>Chi phí nguyên liệu trên giá bán (%) của các bữa có yêu cầu: trước và sau. Trống = chưa có giá.</summary>
        public decimal? FcBefore { get; set; }
        public decimal? FcAfter { get; set; }
        /// <summary>Có yêu cầu chưa tính được chi phí (món chưa có giá thành) – giao diện không hiện số.</summary>
        public bool CostMissing { get; set; }
        /// <summary>Vượt ngưỡng cảnh báo (chỉ cảnh báo, không chặn).</summary>
        public bool FcOver { get; set; }
        /// <summary>Ngày đã có phiếu mua (cảnh báo, không chặn).</summary>
        public List<DateTime> ListPurchasedDate { get; set; } = [];
        public List<MealSpecialRequestLineModel> ListLine { get; set; } = [];
        public List<Guid> ListRequestId { get; set; } = [];
    }

    /// <summary>KHT-FIX-3 (D-232 n): một yêu cầu định lượng đã duyệt, tách tới điểm giao × ngày × bữa × món.</summary>
    public class SpecialPortionPartModel
    {
        public Guid CustomerId { get; set; }
        public Guid? DeliveryLocationId { get; set; }
        public DateTime MealDate { get; set; }
        public string MealType { get; set; } = "";
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        /// <summary>Số suất áp (trống = cả bữa).</summary>
        public decimal? Portions { get; set; }
        /// <summary>Chi phí nguyên liệu thêm của MỘT suất (âm = giảm).</summary>
        public decimal ExtraPerMeal { get; set; }
        public string? StandardText { get; set; }
        public string? SizeText { get; set; }
    }

    /// <summary>Các yêu cầu giống nhau (loại, bữa, món, số gam, lý do) của nhiều điểm giao, nhiều ngày.</summary>
    public class MealSpecialRequestLineModel
    {
        public string? RequestType { get; set; }
        public string? RequestTypeLabel { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public Guid? DishId { get; set; }
        public string? DishName { get; set; }
        public decimal? StandardSize { get; set; }
        public decimal? RequestedSize { get; set; }
        public string? UnitName { get; set; }
        public Guid? TargetMenuId { get; set; }
        public int? TargetOptionNo { get; set; }
        public decimal? Portions { get; set; }
        public string? Reason { get; set; }
        public string? DecisionNote { get; set; }
        public DateTime? DecidedAt { get; set; }
        public decimal Meals { get; set; }
        public decimal ExtraCost { get; set; }
        /// <summary>Chưa tính được chi phí thêm (món chưa có giá thành).</summary>
        public bool CostMissing { get; set; }
        public string? CostMissingText { get; set; }
        /// <summary>Yêu cầu đổi menu: tên menu đích và món chính trước → sau của từng ngày.</summary>
        public string? TargetMenuName { get; set; }
        public List<MealSpecialRequestMenuDayModel> ListMenuDay { get; set; } = [];
        /// <summary>Món không còn trong bữa, bữa không còn suất… – yêu cầu không áp được, tính theo chuẩn.</summary>
        public string? Warning { get; set; }
        public List<DateTime> ListDate { get; set; } = [];
        public List<MealSpecialRequestLocationModel> ListLocation { get; set; } = [];
        public List<Guid> ListRequestId { get; set; } = [];
    }

    public class MealSpecialRequestMenuDayModel
    {
        public DateTime Date { get; set; }
        public string? FromDish { get; set; }
        public string? ToDish { get; set; }
    }

    public class MealSpecialRequestLocationModel
    {
        public Guid? Id { get; set; }
        public string? Name { get; set; }
    }

    /// <summary>Kết quả gửi / quyết / bỏ: số dòng đã làm và dòng không làm được (kèm lý do).</summary>
    public class MealSpecialRequestResultModel
    {
        public Guid? SubmissionId { get; set; }
        public int Count { get; set; }
        public List<string> ListSkipped { get; set; } = [];
    }
}

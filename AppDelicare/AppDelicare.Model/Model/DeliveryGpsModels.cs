namespace AppDelicare.Model.Model
{
    /// <summary>
    /// GV-3 (GAP-GV-03 – anh chốt 22/12): tọa độ đề xuất cho điểm giao từ GPS các lần tài xế giao suất / thu khay / đến điểm (DeliveryEvent.Latitude / Longitude)
    /// – trung vị để bỏ điểm lệch; người dùng bấm xác nhận mới lưu.
    /// </summary>
    public class DeliveryGpsSuggestModel
    {
        public Guid LocationId { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public string? Address { get; set; }
        public decimal? CurrentLatitude { get; set; }
        public decimal? CurrentLongitude { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        /// <summary>Số lần ghi GPS tại điểm (tối đa 30 lần gần nhất).</summary>
        public int Count { get; set; }
        public DateTime? LastAt { get; set; }
        /// <summary>Khoảng cách (m) giữa tọa độ đề xuất và tọa độ đang lưu (null = chưa lưu).</summary>
        public decimal? DistanceMeters { get; set; }
    }
}

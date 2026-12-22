#nullable enable
namespace AppDelicare.Model.Request.Custom
{
    /// <summary>DRV-KM-1: lọc báo cáo quãng đường &amp; nhiên liệu – khoảng ngày giao (tối đa 92 ngày), xe, tài xế.</summary>
    public class TripFuelReportRequest
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public Guid? VehicleId { get; set; }
        public Guid? DriverId { get; set; }
    }
}

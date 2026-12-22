#nullable enable
namespace AppDelicare.Model.Model
{
    /// <summary>DRV-KM-1: một chuyến trong báo cáo quãng đường &amp; nhiên liệu (DeliveryEvent/GetTripFuelReport).</summary>
    public class TripFuelRowModel
    {
        public Guid DeliveryRouteId { get; set; }
        public DateTime DeliveryDate { get; set; }
        public string? RouteNumber { get; set; }
        public Guid? VehicleId { get; set; }
        public string? VehiclePlate { get; set; }
        public string? VehicleType { get; set; }
        public Guid? DriverId { get; set; }
        public string? DriverName { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public DateTime? ActualStart { get; set; }
        public DateTime? ActualEnd { get; set; }
        public int StopCount { get; set; }
        /// <summary>Quãng đường theo định vị điện thoại tài xế (km).</summary>
        public decimal DistanceKm { get; set; }
        public int PositionCount { get; set; }
        /// <summary>Số đoạn đứt quãng (tắt màn hình / mất mạng) – quãng đường các đoạn này chỉ là đường thẳng nối hai đầu.</summary>
        public int GapCount { get; set; }
        /// <summary>OK = đủ tin cậy · GAP = có đoạn đứt (km có thể thấp hơn thực tế) · NONE = không có dữ liệu định vị.</summary>
        public string Reliability { get; set; } = "NONE";
        public string ReliabilityName { get; set; } = string.Empty;
        /// <summary>Định mức lít / 100 km áp cho xe của chuyến (null = chưa đặt định mức).</summary>
        public decimal? LitersPer100Km { get; set; }
        public decimal? FuelLiters { get; set; }
        public decimal? FuelAmount { get; set; }
    }

    /// <summary>DRV-KM-1: cộng theo xe hoặc theo tài xế.</summary>
    public class TripFuelGroupModel
    {
        public Guid? Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Sub { get; set; }
        public int TripCount { get; set; }
        public decimal DistanceKm { get; set; }
        public decimal? FuelLiters { get; set; }
        public decimal? FuelAmount { get; set; }
        public int GapTrips { get; set; }
        public int NoDataTrips { get; set; }
    }

    public class TripFuelReportModel
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        /// <summary>Giá nhiên liệu (đồng / lít) trong cấu hình; 0 = chưa đặt.</summary>
        public decimal PricePerLiter { get; set; }
        public decimal DefaultLitersPer100Km { get; set; }
        /// <summary>Đã đặt định mức (mặc định hoặc theo loại xe) – chưa đặt thì báo cáo chỉ có km.</summary>
        public bool HasNorm { get; set; }
        public int TripCount { get; set; }
        public decimal DistanceKm { get; set; }
        public decimal? FuelLiters { get; set; }
        public decimal? FuelAmount { get; set; }
        public int GapTrips { get; set; }
        public int NoDataTrips { get; set; }
        public List<TripFuelRowModel> ListTrip { get; set; } = [];
        public List<TripFuelGroupModel> ListVehicle { get; set; } = [];
        public List<TripFuelGroupModel> ListDriver { get; set; } = [];
    }
}

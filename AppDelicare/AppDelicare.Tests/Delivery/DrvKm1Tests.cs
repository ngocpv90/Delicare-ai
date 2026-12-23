using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Delivery
{
    /// <summary>
    /// DRV-KM-1: báo cáo quãng đường + nhiên liệu ước tính (DeliveryEvent/GetTripFuelReport · ExportTripFuelReport) – km theo vị trí đã ghi,
    /// chuyến đứt quãng / không có định vị được đánh dấu, lít = km × định mức theo loại xe / 100, tiền = lít × giá; cộng theo xe và tài xế.
    /// </summary>
    public class DrvKm1Tests
    {
        private static readonly DateTime Day = new(2036, 3, 10);

        private static DeliveryEvent Pos(Guid route, DateTime at, decimal lat) => new()
        {
            Id = Guid.NewGuid(), DeliveryRouteId = route, EventType = DeliveryCode.EventPosition, EventAt = at, Latitude = lat, Longitude = 106.70m, SourceChannel = DeliveryCode.SourceAuto,
        };

        [Fact]
        public async Task Trip_fuel_report_sums_km_marks_gaps_and_estimates_fuel()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Day.AddHours(20);
            f.Settings["BusinessRules:Delivery:FuelLitersPer100Km"] = "10";
            f.Settings["BusinessRules:Delivery:FuelLitersPer100KmByType:Xe tải KM1"] = "20";
            f.Settings["BusinessRules:Delivery:FuelPricePerLiter"] = "20000";
            Guid truck = Guid.NewGuid(), van = Guid.NewGuid(), driver = Guid.NewGuid(), rOk = Guid.NewGuid(), rGap = Guid.NewGuid(), rNone = Guid.NewGuid(), rOut = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Vehicle.AddRange(new Vehicle { Id = truck, Code = "XE-KM1-1", LicensePlate = "51C-KM1.01", VehicleType = "Xe tải KM1" },
                    new Vehicle { Id = van, Code = "XE-KM1-2", LicensePlate = "51C-KM1.02", VehicleType = "Xe khác KM1" });
                db.Employee.Add(new Employee { Id = driver, Code = "NV-KM1", EmployeeCode = "NV-KM1", FullName = "Tài xế KM1", Status = "Active" });
                db.DeliveryRoute.AddRange(
                    new DeliveryRoute { Id = rOk, RouteNo = "CX-KM1-1", Code = "CX-KM1-1", DeliveryDate = Day, VehicleId = truck, DriverId = driver, Status = DeliveryRouteStatus.Completed },
                    new DeliveryRoute { Id = rGap, RouteNo = "CX-KM1-2", Code = "CX-KM1-2", DeliveryDate = Day, VehicleId = van, DriverId = driver, Status = DeliveryRouteStatus.Completed },
                    new DeliveryRoute { Id = rNone, RouteNo = "CX-KM1-3", Code = "CX-KM1-3", DeliveryDate = Day, VehicleId = van, Status = DeliveryRouteStatus.Completed },
                    new DeliveryRoute { Id = rOut, RouteNo = "CX-KM1-4", Code = "CX-KM1-4", DeliveryDate = Day.AddDays(5), VehicleId = truck, Status = DeliveryRouteStatus.Planned });
                // 0,01 độ vĩ ≈ 1,11 km. Chuyến 1: 3 điểm liền nhau ≈ 2,2 km. Chuyến 2: 2 điểm cách nhau 40 phút (đứt quãng) ≈ 1,1 km.
                db.DeliveryEvent.AddRange(Pos(rOk, Day.AddHours(9), 10.80m), Pos(rOk, Day.AddHours(9).AddMinutes(5), 10.81m), Pos(rOk, Day.AddHours(9).AddMinutes(10), 10.82m),
                    Pos(rGap, Day.AddHours(10), 10.80m), Pos(rGap, Day.AddHours(10).AddMinutes(40), 10.81m));
                return Task.CompletedTask;
            });
            using var admin = f.CreateAuthorizedClient();
            var d = (await admin.GetResultAsync("/api/DeliveryEvent/GetTripFuelReport?From=2036-03-10&To=2036-03-10")).Ok();
            d.GetProperty("hasNorm").GetBoolean().Should().BeTrue();
            d.GetProperty("tripCount").GetInt32().Should().Be(3);          // chuyến ngày 15 ngoài khoảng
            d.GetProperty("gapTrips").GetInt32().Should().Be(1);
            d.GetProperty("noDataTrips").GetInt32().Should().Be(1);
            var trips = d.GetProperty("listTrip").EnumerateArray().ToDictionary(x => x.GetProperty("routeNumber").GetString()!);
            decimal kmOk = trips["CX-KM1-1"].GetProperty("distanceKm").GetDecimal(), kmGap = trips["CX-KM1-2"].GetProperty("distanceKm").GetDecimal();
            kmOk.Should().BeInRange(2.1m, 2.3m);
            trips["CX-KM1-1"].GetProperty("reliability").GetString().Should().Be("OK");
            trips["CX-KM1-1"].GetProperty("litersPer100Km").GetDecimal().Should().Be(20m);                       // định mức theo loại xe
            trips["CX-KM1-1"].GetProperty("fuelLiters").GetDecimal().Should().Be(Math.Round(kmOk * 20m / 100m, 2));
            trips["CX-KM1-1"].GetProperty("fuelAmount").GetDecimal().Should().Be(Math.Round(Math.Round(kmOk * 20m / 100m, 2) * 20000m, 0));
            trips["CX-KM1-2"].GetProperty("reliability").GetString().Should().Be("GAP");
            trips["CX-KM1-2"].GetProperty("litersPer100Km").GetDecimal().Should().Be(10m);                       // định mức mặc định
            trips["CX-KM1-3"].GetProperty("reliability").GetString().Should().Be("NONE");
            trips["CX-KM1-3"].GetProperty("fuelLiters").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
            d.GetProperty("distanceKm").GetDecimal().Should().Be(kmOk + kmGap);
            var vans = d.GetProperty("listVehicle").EnumerateArray().Single(x => x.GetProperty("name").GetString() == "51C-KM1.02");
            vans.GetProperty("tripCount").GetInt32().Should().Be(2);
            vans.GetProperty("noDataTrips").GetInt32().Should().Be(1);
            d.GetProperty("listDriver").EnumerateArray().Should().Contain(x => x.GetProperty("name").GetString() == "Tài xế KM1" && x.GetProperty("tripCount").GetInt32() == 2)
                .And.Contain(x => x.GetProperty("name").GetString() == "Chưa gán");

            // Lọc theo xe; khoảng ngày sai / quá dài bị từ chối.
            (await admin.GetResultAsync($"/api/DeliveryEvent/GetTripFuelReport?From=2036-03-10&To=2036-03-10&VehicleId={truck}")).Ok().GetProperty("tripCount").GetInt32().Should().Be(1);
            (await admin.GetResultAsync("/api/DeliveryEvent/GetTripFuelReport?From=2036-03-10&To=2036-03-01")).Code.Should().Be(400);
            (await admin.GetResultAsync("/api/DeliveryEvent/GetTripFuelReport?From=2036-01-01&To=2036-12-31")).Code.Should().Be(400);

            // Excel: tệp .xlsx mở được, 3 trang.
            var file = await admin.GetAsync("/api/DeliveryEvent/ExportTripFuelReport?From=2036-03-10&To=2036-03-10");
            file.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            using var wb = new ClosedXML.Excel.XLWorkbook(new MemoryStream(await file.Content.ReadAsByteArrayAsync()));
            wb.Worksheets.Select(w => w.Name).Should().Equal("Theo chuyen", "Theo xe", "Theo tai xe");
            wb.Worksheet(1).Cell(6, 2).GetString().Should().Be("CX-KM1-1");
        }

        [Fact]
        public async Task Without_norm_report_has_km_only()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Day.AddHours(20);
            Guid r = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.DeliveryRoute.Add(new DeliveryRoute { Id = r, RouteNo = "CX-KM1-9", Code = "CX-KM1-9", DeliveryDate = Day, Status = DeliveryRouteStatus.Completed });
                db.DeliveryEvent.AddRange(Pos(r, Day.AddHours(9), 10.80m), Pos(r, Day.AddHours(9).AddMinutes(5), 10.81m));
                return Task.CompletedTask;
            });
            using var admin = f.CreateAuthorizedClient();
            var d = (await admin.GetResultAsync("/api/DeliveryEvent/GetTripFuelReport?From=2036-03-10&To=2036-03-10")).Ok();
            d.GetProperty("hasNorm").GetBoolean().Should().BeFalse();
            d.GetProperty("distanceKm").GetDecimal().Should().BeInRange(1.0m, 1.2m);
            d.GetProperty("fuelLiters").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        }
    }
}

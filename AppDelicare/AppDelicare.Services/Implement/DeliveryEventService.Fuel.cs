#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// DRV-KM-1 (anh yêu cầu 22/12/2026): báo cáo quãng đường từng chuyến + ước tính nhiên liệu, làm căn cứ đối chiếu hóa đơn xăng dầu.
    /// <list type="bullet">
    /// <item>Km = cùng cách tính của bảng theo dõi xe (<see cref="Travel"/> – vị trí điện thoại tài xế tự gửi). Chuyến có đoạn đứt quãng / không có định vị được đánh dấu rõ
    /// để kế toán không lấy nhầm số thiếu làm căn cứ.</item>
    /// <item>Lít = km × định mức / 100; tiền = lít × giá. GAP-FUEL-01 (PROPOSED – BA/PO CONFIRM): bảng Vehicle chưa có cột định mức, chưa có bảng giá / hóa đơn nhiên liệu
    /// → định mức và giá đọc từ cấu hình <c>BusinessRules:Delivery</c> (FuelLitersPer100Km, FuelLitersPer100KmByType theo Vehicle.VehicleType, FuelPricePerLiter). Chưa đặt → chỉ có km.</item>
    /// <item>Chỉ đọc – không ghi bảng nào.</item>
    /// </list>
    /// </summary>
    public partial class DeliveryEventService
    {
        private const int FuelReportMaxDays = 92;

        public async Task<IResult<TripFuelReportModel>> GetTripFuelReport(TripFuelReportRequest request)
        {
            try
            {
                DateTime today = _clock.Now.Date;
                DateTime from = (request.From ?? new DateTime(today.Year, today.Month, 1)).Date, to = (request.To ?? today).Date;
                if (to < from)
                {
                    return Result<TripFuelReportModel>.Fail(ConstantHelper.Message.TripFuelRangeInvalid);
                }
                if ((to - from).TotalDays > FuelReportMaxDays)
                {
                    return Result<TripFuelReportModel>.Fail(string.Format(ConstantHelper.Message.TripFuelRangeTooLong, FuelReportMaxDays));
                }
                var db = _unitOfWork.DbContext;
                DateTime next = to.AddDays(1);
                var routeQuery = db.DeliveryRoute.AsNoTracking().Where(r => !r.IsDeleted && r.DeliveryDate >= from && r.DeliveryDate < next);
                if (request.VehicleId is { } vehicleId && vehicleId != Guid.Empty)
                {
                    routeQuery = routeQuery.Where(r => r.VehicleId == vehicleId);
                }
                if (request.DriverId is { } driverId && driverId != Guid.Empty)
                {
                    routeQuery = routeQuery.Where(r => r.DriverId == driverId);
                }
                var routes = await routeQuery.Select(r => new { r.Id, r.DeliveryDate, Number = r.RouteNo ?? r.Code, r.VehicleId, r.DriverId, r.Status, r.ActualStart, r.ActualEnd })
                    .OrderBy(r => r.DeliveryDate).ThenBy(r => r.Number).ToListAsync();
                var routeIds = routes.Select(r => r.Id).ToList();
                var vehicleIds = routes.Where(r => r.VehicleId != null).Select(r => r.VehicleId!.Value).Distinct().ToList();
                var vehicles = await db.Vehicle.AsNoTracking().Where(v => vehicleIds.Contains(v.Id)).Select(v => new { v.Id, Plate = v.LicensePlate ?? v.Code, v.VehicleType }).ToDictionaryAsync(v => v.Id);
                var driverIds = routes.Where(r => r.DriverId != null).Select(r => r.DriverId!.Value).Distinct().ToList();
                var drivers = await db.Employee.AsNoTracking().Where(e => driverIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.FullName);
                var stopCounts = await db.DeliveryStop.AsNoTracking().Where(s => !s.IsDeleted && routeIds.Contains(s.DeliveryRouteId))
                    .GroupBy(s => s.DeliveryRouteId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.N);
                var points = await db.DeliveryEvent.AsNoTracking()
                    .Where(e => !e.IsDeleted && e.Latitude != null && e.Longitude != null && routeIds.Contains(e.DeliveryRouteId))
                    .OrderBy(e => e.EventAt).ThenBy(e => e.CreatedDate)
                    .Select(e => new DeliveryEventItemModel { DeliveryRouteId = e.DeliveryRouteId, EventAt = e.EventAt, Latitude = e.Latitude, Longitude = e.Longitude }).ToListAsync();
                var travelOf = points.GroupBy(p => p.DeliveryRouteId).ToDictionary(g => g.Key, g => Travel(g.ToList()));

                var d = _rules.Delivery;
                decimal price = Math.Max(0m, d.FuelPricePerLiter);
                var byType = new Dictionary<string, decimal>(d.FuelLitersPer100KmByType ?? [], StringComparer.OrdinalIgnoreCase);
                decimal? NormOf(string? type) => !string.IsNullOrWhiteSpace(type) && byType.TryGetValue(type.Trim(), out decimal n) && n > 0 ? n : d.FuelLitersPer100Km > 0 ? d.FuelLitersPer100Km : null;

                var rows = routes.Select(r =>
                {
                    var v = r.VehicleId is { } vid ? vehicles.GetValueOrDefault(vid) : null;
                    var t = travelOf.GetValueOrDefault(r.Id);
                    decimal km = t?.DistanceKm ?? 0m;
                    // Dưới 2 vị trí thì không tính được quãng đường nào.
                    string rel = t == null || t.PositionCount < 2 ? "NONE" : t.GapCount > 0 ? "GAP" : "OK";
                    decimal? norm = NormOf(v?.VehicleType);
                    decimal? liters = norm is { } n && rel != "NONE" ? Math.Round(km * n / 100m, 2) : null;
                    return new TripFuelRowModel
                    {
                        DeliveryRouteId = r.Id, DeliveryDate = r.DeliveryDate.Date, RouteNumber = r.Number, VehicleId = r.VehicleId, VehiclePlate = v?.Plate, VehicleType = v?.VehicleType,
                        DriverId = r.DriverId, DriverName = r.DriverId is { } did ? drivers.GetValueOrDefault(did) : null,
                        Status = r.Status, StatusName = DeliveryRouteStatus.Label(r.Status), ActualStart = r.ActualStart, ActualEnd = r.ActualEnd,
                        StopCount = stopCounts.GetValueOrDefault(r.Id), DistanceKm = km, PositionCount = t?.PositionCount ?? 0, GapCount = t?.GapCount ?? 0,
                        Reliability = rel,
                        ReliabilityName = rel == "OK" ? "Đủ dữ liệu" : rel == "GAP" ? $"Đứt {t!.GapCount} đoạn – km có thể thiếu" : "Không có định vị",
                        LitersPer100Km = norm, FuelLiters = liters, FuelAmount = liters is { } l && price > 0 ? Math.Round(l * price, 0) : null,
                    };
                }).ToList();

                static decimal? Sum(IEnumerable<decimal?> values) { var list = values.Where(x => x != null).ToList(); return list.Count == 0 ? null : list.Sum(); }
                List<TripFuelGroupModel> Group(Func<TripFuelRowModel, Guid?> key, Func<TripFuelRowModel, string?> name, Func<TripFuelRowModel, string?> sub)
                    => rows.GroupBy(key).Select(g => new TripFuelGroupModel
                    {
                        Id = g.Key, Name = g.Key == null ? "Chưa gán" : name(g.First()) ?? "Chưa rõ", Sub = g.Key == null ? null : sub(g.First()),
                        TripCount = g.Count(), DistanceKm = g.Sum(x => x.DistanceKm), FuelLiters = Sum(g.Select(x => x.FuelLiters)), FuelAmount = Sum(g.Select(x => x.FuelAmount)),
                        GapTrips = g.Count(x => x.Reliability == "GAP"), NoDataTrips = g.Count(x => x.Reliability == "NONE"),
                    }).OrderByDescending(x => x.DistanceKm).ThenBy(x => x.Name).ToList();

                return Result<TripFuelReportModel>.Success(new TripFuelReportModel
                {
                    From = from, To = to, PricePerLiter = price, DefaultLitersPer100Km = Math.Max(0m, d.FuelLitersPer100Km),
                    HasNorm = d.FuelLitersPer100Km > 0 || byType.Values.Any(x => x > 0),
                    TripCount = rows.Count, DistanceKm = rows.Sum(x => x.DistanceKm), FuelLiters = Sum(rows.Select(x => x.FuelLiters)), FuelAmount = Sum(rows.Select(x => x.FuelAmount)),
                    GapTrips = rows.Count(x => x.Reliability == "GAP"), NoDataTrips = rows.Count(x => x.Reliability == "NONE"),
                    ListTrip = rows,
                    ListVehicle = Group(x => x.VehicleId, x => x.VehiclePlate, x => x.VehicleType),
                    ListDriver = Group(x => x.DriverId, x => x.DriverName, _ => null),
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTripFuelReport: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<FileContentModel>> ExportTripFuelReport(TripFuelReportRequest request)
        {
            var report = await GetTripFuelReport(request);
            if (report.Data == null)
            {
                return Result<FileContentModel>.Fail(report.ResponseMessage ?? ConstantHelper.Message.InternalServer);
            }
            var m = report.Data;
            using var wb = new XLWorkbook();
            var green = XLColor.FromHtml("#91AF42");
            void Head(IXLWorksheet ws, int row, string[] head)
            {
                for (int i = 0; i < head.Length; i++)
                {
                    ws.Cell(row, i + 1).Value = head[i];
                }
                ws.Range(row, 1, row, head.Length).Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(green).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Alignment.SetWrapText();
            }
            void Title(IXLWorksheet ws, int cols, string title)
            {
                ws.Range(1, 1, 1, cols).Merge().Value = title;
                ws.Range(1, 1, 1, cols).Style.Font.SetBold().Font.SetFontSize(14).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                ws.Range(2, 1, 2, cols).Merge().Value = $"Từ {m.From:dd/MM/yyyy} đến {m.To:dd/MM/yyyy} · Quãng đường theo định vị điện thoại tài xế · "
                    + (m.HasNorm ? $"Giá nhiên liệu: {(m.PricePerLiter > 0 ? m.PricePerLiter.ToString("#,##0") + " đồng / lít" : "chưa đặt")}" : "Chưa đặt định mức nhiên liệu – chỉ có số km");
                ws.Range(3, 1, 3, cols).Merge().Value = "Lưu ý: chuyến \"Đứt … đoạn\" hoặc \"Không có định vị\" có số km thấp hơn thực tế – đối chiếu thêm đồng hồ xe trước khi dùng làm căn cứ thanh toán.";
                ws.Range(3, 1, 3, cols).Style.Font.SetItalic().Font.SetFontColor(XLColor.FromHtml("#B45309"));
            }
            void Finish(IXLWorksheet ws, int first, int last, int cols)
            {
                ws.Range(first, 1, Math.Max(last, first), cols).Style.Border.SetInsideBorder(XLBorderStyleValues.Thin).Border.SetOutsideBorder(XLBorderStyleValues.Thin);
                ws.Columns(1, cols).AdjustToContents(first, Math.Max(last, first));
                ws.SheetView.FreezeRows(first);
            }

            var w1 = wb.Worksheets.Add("Theo chuyen");
            string[] h1 = ["Ngày giao", "Chuyến", "Biển số", "Loại xe", "Tài xế", "Trạng thái", "Xuất phát", "Kết thúc", "Số điểm giao", "Quãng đường (km)", "Độ tin cậy", "Định mức (lít / 100 km)", "Nhiên liệu ước tính (lít)", "Thành tiền ước tính (đồng)"];
            Title(w1, h1.Length, "BÁO CÁO QUÃNG ĐƯỜNG VÀ NHIÊN LIỆU THEO CHUYẾN");
            Head(w1, 5, h1);
            int r = 5;
            foreach (var x in m.ListTrip)
            {
                r++;
                w1.Cell(r, 1).Value = x.DeliveryDate; w1.Cell(r, 1).Style.DateFormat.Format = "dd/MM/yyyy";
                w1.Cell(r, 2).Value = x.RouteNumber ?? string.Empty;
                w1.Cell(r, 3).Value = x.VehiclePlate ?? string.Empty;
                w1.Cell(r, 4).Value = x.VehicleType ?? string.Empty;
                w1.Cell(r, 5).Value = x.DriverName ?? string.Empty;
                w1.Cell(r, 6).Value = x.StatusName ?? string.Empty;
                if (x.ActualStart is { } s) { w1.Cell(r, 7).Value = s; w1.Cell(r, 7).Style.DateFormat.Format = "HH:mm"; }
                if (x.ActualEnd is { } e) { w1.Cell(r, 8).Value = e; w1.Cell(r, 8).Style.DateFormat.Format = "HH:mm"; }
                w1.Cell(r, 9).Value = x.StopCount;
                w1.Cell(r, 10).Value = x.DistanceKm;
                w1.Cell(r, 11).Value = x.ReliabilityName;
                if (x.Reliability != "OK") { w1.Cell(r, 11).Style.Font.SetFontColor(XLColor.FromHtml("#B45309")); }
                if (x.LitersPer100Km is { } n) { w1.Cell(r, 12).Value = n; }
                if (x.FuelLiters is { } l) { w1.Cell(r, 13).Value = l; }
                if (x.FuelAmount is { } a) { w1.Cell(r, 14).Value = a; }
            }
            r++;
            w1.Cell(r, 1).Value = "Tổng cộng"; w1.Cell(r, 9).Value = m.TripCount + " chuyến"; w1.Cell(r, 10).Value = m.DistanceKm;
            if (m.FuelLiters is { } tl) { w1.Cell(r, 13).Value = tl; }
            if (m.FuelAmount is { } ta) { w1.Cell(r, 14).Value = ta; }
            w1.Range(r, 1, r, h1.Length).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#EFF5E5"));
            w1.Range(6, 10, r, 10).Style.NumberFormat.Format = "#,##0.0"; w1.Range(6, 12, r, 13).Style.NumberFormat.Format = "#,##0.00"; w1.Range(6, 14, r, 14).Style.NumberFormat.Format = "#,##0";
            Finish(w1, 5, r, h1.Length);

            void GroupSheet(string name, string title, string first, bool sub, List<TripFuelGroupModel> list)
            {
                var ws = wb.Worksheets.Add(name);
                string[] h = sub ? [first, "Loại xe", "Số chuyến", "Quãng đường (km)", "Nhiên liệu ước tính (lít)", "Thành tiền ước tính (đồng)", "Chuyến đứt quãng", "Chuyến không có định vị"]
                    : [first, "Số chuyến", "Quãng đường (km)", "Nhiên liệu ước tính (lít)", "Thành tiền ước tính (đồng)", "Chuyến đứt quãng", "Chuyến không có định vị"];
                Title(ws, h.Length, title);
                Head(ws, 5, h);
                int row = 5, o = sub ? 1 : 0;
                foreach (var g in list)
                {
                    row++;
                    ws.Cell(row, 1).Value = g.Name;
                    if (sub) { ws.Cell(row, 2).Value = g.Sub ?? string.Empty; }
                    ws.Cell(row, 2 + o).Value = g.TripCount;
                    ws.Cell(row, 3 + o).Value = g.DistanceKm;
                    if (g.FuelLiters is { } l) { ws.Cell(row, 4 + o).Value = l; }
                    if (g.FuelAmount is { } a) { ws.Cell(row, 5 + o).Value = a; }
                    ws.Cell(row, 6 + o).Value = g.GapTrips;
                    ws.Cell(row, 7 + o).Value = g.NoDataTrips;
                }
                ws.Range(6, 3 + o, Math.Max(row, 6), 3 + o).Style.NumberFormat.Format = "#,##0.0"; ws.Range(6, 4 + o, Math.Max(row, 6), 4 + o).Style.NumberFormat.Format = "#,##0.00"; ws.Range(6, 5 + o, Math.Max(row, 6), 5 + o).Style.NumberFormat.Format = "#,##0";
                Finish(ws, 5, row, h.Length);
            }
            GroupSheet("Theo xe", "QUÃNG ĐƯỜNG VÀ NHIÊN LIỆU THEO XE", "Biển số", true, m.ListVehicle);
            GroupSheet("Theo tai xe", "QUÃNG ĐƯỜNG VÀ NHIÊN LIỆU THEO TÀI XẾ", "Tài xế", false, m.ListDriver);

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return Result<FileContentModel>.Success(new FileContentModel
            {
                Content = ms.ToArray(), ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                FileName = $"Quang_duong_nhien_lieu_{m.From:yyyyMMdd}_{m.To:yyyyMMdd}.xlsx",
            }, ConstantHelper.Message.GetAllSuccessfully);
        }
    }
}

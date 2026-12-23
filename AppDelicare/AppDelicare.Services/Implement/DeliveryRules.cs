using System.Globalization;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// T19 (Pilot P8) – quy tắc dùng chung của giao vận (lớp tĩnh, không đăng ký DI, dùng DbContext / transaction của service gọi):
    /// nhiệt độ giao (DeliveryEvent TEMP_CHECK + TemperatureLog DELIVERY, sổ chỉ ghi thêm), điều kiện xuất phát (mẻ đã đóng gói, đã lưu mẫu, nhiệt độ ≥ 60 °C),
    /// chi tiết chuyến, tạo phản ánh PA-, mẫu in Biên bản giao hàng.
    /// </summary>
    public static class DeliveryRules
    {
        /// <summary>FIX-E2E-1.3 (#8, D-163 d N3): đơn hàng xếp chuyến được – cùng nguồn màn Chia suất / Đơn giao (Đã chốt + Đang sản xuất).</summary>
        public static readonly string[] DispatchableOrderStatus = [OrderStatus.Locked, OrderStatus.InProduction];

        public static string Num(decimal value) => ProductionRules.Num(value);

        /// <summary>
        /// BOT-1.7d (BOT_TELEGRAM §5.1 DELIVERY_TEMP_LOW): lần đo nhiệt độ giao dưới ngưỡng (đã ghi kèm hành động khắc phục) → 🔴 điều phối (quyền Thêm chuyến xe),
        /// sự việc (nút Nhận xử lý, leo thang 10′ → COO). Gọi TRONG transaction nghiệp vụ, lỗi không làm hỏng nghiệp vụ. Trừ người vừa đo.
        /// </summary>
        public static async Task NotifyTempLowAsync(INotificationService notifications, DatabaseContext db, DeliveryRoute route, Guid? stopId, decimal temperature,
            BusinessRulesOptions rules, string? corrective, DateTime at, Guid? except)
        {
            string? customer = stopId == null ? null : await (from s in db.DeliveryStop.AsNoTracking()
                                                              join c in db.Customer.AsNoTracking() on s.CustomerId equals c.Id
                                                              where s.Id == stopId
                                                              select c.Name).FirstOrDefaultAsync();
            await AppDelicare.Services.Implement.Messaging.BusinessNotifier.ToMenusAsync(notifications, db, AppDelicare.Services.Implement.Messaging.NotificationCatalog.DeliveryTempLow, ["#/log-route"],
                new
                {
                    title = $"Chuyến {RouteNumber(route)}" + (customer != null ? " – " + customer : string.Empty),
                    detail = (stopId == null ? "Nhiệt độ xuất phát " : "Nhiệt độ bàn giao ") + Num(temperature) + " °C < " + Num(rules.DeliveryTempMinC) + " °C",
                    lines = string.IsNullOrWhiteSpace(corrective) ? null : new[] { "Khắc phục: " + corrective.Trim() },
                },
                $"{AppDelicare.Services.Implement.Messaging.NotificationCatalog.DeliveryTempLow}:{route.Id:N}:{(stopId is { } sid ? sid.ToString("N") : "depart")}:{at:yyyyMMddHHmmss}",
                buttons: [new AppDelicare.Services.Implement.Messaging.NotificationButton("🚚 Mở chuyến", AppDelicare.Services.Implement.Messaging.BusinessNotifier.Callback("dlv", "r", route.Id))],
                except: except, requireAdd: true);
        }

        public static string RouteNumber(DeliveryRoute route) => route.RouteNo ?? route.Code ?? route.Id.ToString("N")[..8];

        public static string StopName(DeliveryStop stop, string? locationName) => $"#{stop.SequenceNo} {locationName}".Trim();

        public static decimal OrderQuantity(Order order, IEnumerable<OrderLine> lines)
            => order.TotalQuantity is > 0 ? order.TotalQuantity.Value : lines.Where(l => !l.IsDeleted && l.OrderId == order.Id).Sum(l => l.Quantity);

        public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        /// <summary>
        /// BE2.1 (spec 10.3) – trạng thái thực hiện giao của 1 đơn giao: dòng DeliveryExecution mới nhất; chưa có → suy theo đơn giao / điểm dừng
        /// (READY → DISPATCHED / ARRIVED → DELIVERED / FAILED). Dùng chung cho DeliveryExecution/GetBoard và dashboard (BE3.5) để số liệu khớp.
        /// </summary>
        public static string ExecutionStatus(DeliveryOrder d, DeliveryStop? stop, DeliveryExecution? execution)
            => execution?.Status ?? d.Status switch
            {
                DeliveryOrderStatus.InTransit => stop?.StopStatus == DeliveryStopStatus.Arrived ? DeliveryExecutionStatus.Arrived : DeliveryExecutionStatus.Dispatched,
                DeliveryOrderStatus.Delivered => DeliveryExecutionStatus.Delivered,
                DeliveryOrderStatus.Failed => DeliveryExecutionStatus.Failed,
                _ => DeliveryExecutionStatus.Ready,
            };

        // ============================================================ BE2.1 – số suất của đơn giao (GAP-DLV-08), suất còn lại của đơn hàng

        /// <summary>Thẻ số suất cũ <c>[SUAT:n]</c> ở đầu Note (GAP-COL-1 P2: số suất nay ở cột DeliveryOrder.MealQuantity) – chỉ để bỏ thẻ khi hiển thị dữ liệu cũ.</summary>
        private static decimal? LegacyMealTag(string? note)
        {
            if (string.IsNullOrEmpty(note) || !note.StartsWith(DeliveryCode.MealTagPrefix, StringComparison.Ordinal))
            {
                return null;
            }
            int end = note.IndexOf(']');
            return end > DeliveryCode.MealTagPrefix.Length
                && decimal.TryParse(note[DeliveryCode.MealTagPrefix.Length..end], NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value) ? value : null;
        }

        /// <summary>Ghi chú đơn giao khi gán chuyến: <c>Chuyến CX-… – &lt;ghi chú cũ bỏ phần "Chuyến …" cũ&gt;</c> (số suất ở cột MealQuantity).</summary>
        public static string RouteNote(string routeNo, string? note)
        {
            string? rest = NoteText(note);
            if (rest != null && rest.StartsWith("Chuyến ", StringComparison.Ordinal))
            {
                int cut = rest.IndexOf(" – ", StringComparison.Ordinal);
                rest = cut < 0 ? null : Clean(rest[(cut + 3)..]);
            }
            return rest == null ? "Chuyến " + routeNo : "Chuyến " + routeNo + " – " + rest;
        }

        /// <summary>Ghi chú không có tag số suất (hiển thị).</summary>
        public static string? NoteText(string? note)
            => LegacyMealTag(note) == null ? note : Clean(note![(note!.IndexOf(']') + 1)..]);

        /// <summary>Số suất của từng đơn giao: điểm dừng còn hiệu lực (PlannedMealQty) → cột MealQuantity → 0.</summary>
        public static async Task<Dictionary<Guid, decimal>> DeliveryOrderMealsAsync(DatabaseContext db, IReadOnlyCollection<DeliveryOrder> deliveryOrders)
        {
            var ids = deliveryOrders.Select(d => d.Id).ToList();
            var stops = await db.DeliveryStop.AsNoTracking().Where(s => !s.IsDeleted && s.DeliveryOrderId != null && ids.Contains(s.DeliveryOrderId.Value))
                .Select(s => new { DeliveryOrderId = s.DeliveryOrderId!.Value, s.PlannedMealQty }).ToListAsync();
            return deliveryOrders.ToDictionary(d => d.Id,
                d => stops.FirstOrDefault(s => s.DeliveryOrderId == d.Id)?.PlannedMealQty ?? d.MealQuantity ?? 0m);
        }

        /// <summary>Suất đã nằm trong đơn giao còn hiệu lực (Kế hoạch / Đang giao / Đã giao) của từng đơn hàng; <paramref name="exceptId"/> = bỏ qua 1 đơn giao.</summary>
        public static async Task<Dictionary<Guid, decimal>> AllocatedMealsAsync(DatabaseContext db, IReadOnlyCollection<Guid> orderIds, Guid? exceptId = null)
        {
            var active = await db.DeliveryOrder.AsNoTracking()
                .Where(d => !d.IsDeleted && orderIds.Contains(d.OrderId) && DeliveryOrderStatus.Active.Contains(d.Status!) && d.Id != exceptId).ToListAsync();
            var meals = await DeliveryOrderMealsAsync(db, active);
            return active.GroupBy(d => d.OrderId).ToDictionary(g => g.Key, g => g.Sum(d => meals[d.Id]));
        }

        /// <summary>Suất của đơn hàng chưa lập đơn giao còn hiệu lực = tổng suất đơn − Σ suất đơn giao còn hiệu lực.</summary>
        public static async Task<Dictionary<Guid, decimal>> RemainingMealsAsync(DatabaseContext db, IReadOnlyCollection<Order> orders, Guid? exceptDeliveryOrderId = null)
        {
            var orderIds = orders.Select(o => o.Id).ToList();
            var lines = await db.OrderLine.AsNoTracking().Where(l => !l.IsDeleted && orderIds.Contains(l.OrderId)).ToListAsync();
            var allocated = await AllocatedMealsAsync(db, orderIds, exceptDeliveryOrderId);
            return orders.ToDictionary(o => o.Id, o => OrderQuantity(o, lines) - allocated.GetValueOrDefault(o.Id));
        }

        // ============================================================ GH-1.1 (D-194 gói 3) – giao hàng theo ca

        /// <summary>Ca mặc định (<c>ProductionDefaultShiftCode</c>) cho dòng đơn chưa gán ca.</summary>
        public static async Task<Guid?> DefaultShiftIdAsync(DatabaseContext db, BusinessRulesOptions rules)
            => await db.Shift.AsNoTracking().Where(s => s.Code == rules.ProductionDefaultShiftCode && !s.IsDeleted).Select(s => (Guid?)s.Id).FirstOrDefaultAsync();

        /// <summary>
        /// GH-1.1 ①: suất còn lại của từng (đơn hàng × ca). Ca = <c>OrderLine.ShiftId</c>, dòng chưa gán ca → ca mặc định; Σ dòng lệch tổng đơn → phần lệch dồn vào ca nhiều suất nhất.
        /// Trừ suất đơn giao còn hiệu lực CÙNG ca (<c>DeliveryOrder.ShiftId</c>). Đơn đã có đơn giao cũ không ca (trước GH-1) → giữ cách cũ: 1 dòng ca trống = tổng − đã lập.
        /// </summary>
        public static async Task<List<(Order Order, Guid? ShiftId, decimal Quantity)>> RemainingByShiftAsync(DatabaseContext db, IReadOnlyCollection<Order> orders, BusinessRulesOptions rules,
            Guid? exceptDeliveryOrderId = null)
        {
            var orderIds = orders.Select(o => o.Id).ToList();
            var lines = await db.OrderLine.AsNoTracking().Where(l => !l.IsDeleted && orderIds.Contains(l.OrderId)).ToListAsync();
            var active = await db.DeliveryOrder.AsNoTracking()
                .Where(d => !d.IsDeleted && orderIds.Contains(d.OrderId) && DeliveryOrderStatus.Active.Contains(d.Status!) && d.Id != exceptDeliveryOrderId).ToListAsync();
            var meals = await DeliveryOrderMealsAsync(db, active);
            Guid? fallback = await DefaultShiftIdAsync(db, rules);
            var result = new List<(Order, Guid?, decimal)>();
            foreach (var order in orders)
            {
                decimal total = OrderQuantity(order, lines);
                var dos = active.Where(d => d.OrderId == order.Id).ToList();
                if (dos.Any(d => d.ShiftId == null))
                {
                    result.Add((order, null, total - dos.Sum(d => meals[d.Id])));
                    continue;
                }
                var byShift = lines.Where(l => l.OrderId == order.Id).GroupBy(l => l.ShiftId ?? fallback)
                    .Select(g => (ShiftId: g.Key, Quantity: g.Sum(l => l.Quantity))).OrderByDescending(g => g.Quantity).ToList();
                if (byShift.Count == 0)
                {
                    byShift.Add((fallback, total));
                }
                else if (byShift.Sum(g => g.Quantity) != total)
                {
                    byShift[0] = (byShift[0].ShiftId, Math.Max(0m, byShift[0].Quantity + total - byShift.Sum(g => g.Quantity)));
                }
                foreach (var g in byShift)
                {
                    result.Add((order, g.ShiftId, g.Quantity - dos.Where(d => d.ShiftId == g.ShiftId).Sum(d => meals[d.Id])));
                }
            }
            return result;
        }

        /// <summary>
        /// GH-1.1 ④: giờ giao dự kiến của điểm trên chuyến của ca – khung giờ nhận của điểm nếu nằm trong ca; không thì giờ bắt đầu ca − <c>Delivery.ArriveBeforeShiftMinutes</c>.
        /// Ca không có giờ bắt đầu → khung giờ của điểm (cách cũ).
        /// </summary>
        public static DateTime? ShiftArrival(DateTime date, Shift? shift, TimeSpan? windowFrom, BusinessRulesOptions rules)
        {
            if (shift?.StartTime is not { } start)
            {
                return windowFrom is { } w ? date.Add(w) : null;
            }
            TimeSpan end = shift.EndTime is { } e && e > start ? e : start.Add(TimeSpan.FromHours(4));
            if (windowFrom is { } from && from >= start.Subtract(TimeSpan.FromMinutes(rules.Delivery.ArriveBeforeShiftMinutes)) && from <= end)
            {
                return date.Add(from);
            }
            return date.Add(start).AddMinutes(-rules.Delivery.ArriveBeforeShiftMinutes);
        }

        /// <summary>
        /// GH-1.1 ⑧: hạn giao của điểm để tính "trễ" – khung nhận (đến) của điểm nếu nằm trong ca; không thì giờ bắt đầu ca. Không ca → khung nhận cả ngày (cách cũ).
        /// </summary>
        public static DateTime? ShiftDeadline(DateTime day, Shift? shift, TimeSpan? windowTo, BusinessRulesOptions rules)
        {
            if (shift?.StartTime is not { } start)
            {
                return windowTo is { } w ? day + w : null;
            }
            TimeSpan end = shift.EndTime is { } e && e > start ? e : start.Add(TimeSpan.FromHours(4));
            return windowTo is { } to && to >= start.Subtract(TimeSpan.FromMinutes(rules.Delivery.ArriveBeforeShiftMinutes)) && to <= end ? day + to : day + start;
        }

        /// <summary>Đơn giao đã có dòng xếp hàng Loaded (đã lên xe).</summary>
        /// <summary>
        /// Đã xếp lên xe của CHUYẾN HIỆN TẠI. UI-6.49 (2): đơn giao thất bại mở lại (Cần giao lại – bỏ chuyến cũ) không còn tính là đã xếp → gán sang chuyến khác
        /// và xếp lại được; dòng xếp xe của chuyến cũ giữ nguyên làm lịch sử.
        /// </summary>
        /// <summary>UI-6.49 (6) (D-127 e): mục duyệt "Phê duyệt › Xếp xe chưa đủ hàng" (#/wf-inbox?type=log-load-short) – Load kèm OverrideReason khi chuyến chưa đủ thực đơn.</summary>
        public const string LoadShortApproveScreen = "log-load-short";

        /// <summary>GH-2.3 (D-198 f): màn Chuyến của tôi – nhóm Tài xế (OPS-DRV) chỉ có quyền này, không có quyền điều phối.</summary>
        public const string MyTripScreen = "log-my-trip";

        /// <summary>
        /// GH-2.1 (D-198 f): người có Sửa "Giao hàng hôm nay" (điều phối) thao tác mọi chuyến; người chỉ có Sửa "Chuyến của tôi" (tài xế) chỉ thao tác chuyến mình là tài xế
        /// (nhân viên gắn tài khoản = DeliveryRoute.DriverId). Trả câu lỗi (null = được).
        /// </summary>
        public static async Task<string?> DriverScopeErrorAsync(IPermissionService permissions, DatabaseContext db, Guid userId, DeliveryRoute route)
        {
            var perms = await permissions.GetAsync(userId);
            if (permissions.IsAllowed(perms, "log-route", PermissionAction.Edit))
            {
                return null;
            }
            var employee = await Identity.PersonLink.EmployeeOfUserAsync(db, userId);
            return employee != null && route.DriverId == employee.Id ? null : string.Format(ConstantHelper.Message.RouteNotMyTrip, RouteNumber(route));
        }
        /// <summary>LOG2-E19-1: loại yêu cầu duyệt "Xếp xe chưa đủ hàng" (BusinessId = chuyến).</summary>
        public const string LoadShortBusinessType = "DELIVERY_LOAD_SHORT";

        public static Task<bool> IsLoadedAsync(DatabaseContext db, Guid deliveryOrderId)
            => db.DeliveryLoading.AsNoTracking().AnyAsync(l => !l.IsDeleted && l.DeliveryOrderId == deliveryOrderId && l.Status == DeliveryLoadingStatus.Loaded
                && db.DeliveryOrder.Any(d => d.Id == deliveryOrderId && d.DeliveryRouteId == l.DeliveryRouteId));

        /// <summary>
        /// Đánh số lại điểm dừng của 1 chuyến – ràng buộc UNIQUE (DeliveryRouteId, SequenceNo) tính cả dòng đã xóa mềm (DDL UQ_DeliveryStop_Route_Sequence):
        /// bước 1 đổi các điểm liên quan sang số âm tạm (nhỏ hơn mọi số đang có), lưu; bước 2 gán số cuối, lưu. Điểm bị bỏ (<paramref name="removed"/>) giữ số âm.
        /// <paramref name="ordered"/> = các điểm còn hiệu lực theo thứ tự mới (đánh 1..n) – hoặc <paramref name="finalNumbers"/> nếu có số cụ thể.
        /// </summary>
        public static async Task ResequenceAsync(IUnitOfWork uow, Guid routeId, IReadOnlyList<DeliveryStop> ordered, IReadOnlyCollection<DeliveryStop>? removed = null,
            IReadOnlyDictionary<Guid, int>? finalNumbers = null)
        {
            var db = uow.DbContext;
            int min = Math.Min(0, await db.DeliveryStop.Where(s => s.DeliveryRouteId == routeId).Select(s => (int?)s.SequenceNo).MinAsync() ?? 0);
            var all = ordered.Concat(removed ?? []).ToList();
            int temp = min - 1;
            foreach (var stop in all)
            {
                stop.SequenceNo = temp--;
                uow.DeliveryStopRepository.Update(stop);
            }
            await uow.DeliveryStopRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            for (int i = 0; i < ordered.Count; i++)
            {
                ordered[i].SequenceNo = finalNumbers != null && finalNumbers.TryGetValue(ordered[i].Id, out int n) ? n : i + 1;
                uow.DeliveryStopRepository.Update(ordered[i]);
            }
            await uow.DeliveryStopRepository.CommitAsync(ConstantHelper.TypeSave.Update);
        }

        /// <summary>Số âm chưa dùng cho điểm dừng sắp xóa mềm (giải phóng số thứ tự – xem <see cref="ResequenceAsync"/>).</summary>
        public static async Task<int> FreeNegativeSequenceAsync(DatabaseContext db, Guid routeId)
            => Math.Min(0, await db.DeliveryStop.Where(s => s.DeliveryRouteId == routeId).Select(s => (int?)s.SequenceNo).MinAsync() ?? 0) - 1;

        /// <summary>Cập nhật / tạo dòng thực hiện giao (DeliveryExecution) của đơn giao theo bước (spec 10.3). Không lưu.</summary>
        public static void SyncExecution(IUnitOfWork uow, DeliveryOrder deliveryOrder, Guid? routeId, string status, DateTime at, string? remark = null,
            string? driverName = null, string? vehicleCode = null)
        {
            var execution = uow.DeliveryExecutionRepository.GetAll().Where(e => e.DeliveryOrderId == deliveryOrder.Id && !e.IsDeleted)
                .OrderByDescending(e => e.CreatedDate).FirstOrDefault();
            if (execution == null)
            {
                execution = new DeliveryExecution { Id = Guid.NewGuid(), DeliveryOrderId = deliveryOrder.Id };
                uow.DeliveryExecutionRepository.Add(execution);
            }
            else
            {
                uow.DeliveryExecutionRepository.Update(execution);
            }
            execution.DeliveryRouteId = routeId ?? execution.DeliveryRouteId;
            execution.Status = status;
            execution.DriverName = driverName ?? execution.DriverName;
            execution.VehicleCode = vehicleCode ?? execution.VehicleCode;
            switch (status)
            {
                case DeliveryExecutionStatus.Dispatched:
                    execution.DispatchedAt = at;
                    execution.DepartedAt = at;
                    break;
                case DeliveryExecutionStatus.Arrived:
                    execution.ArrivedAt = at;
                    break;
                case DeliveryExecutionStatus.Delivered:
                    execution.DeliveredAt = at;
                    execution.ArrivedAt ??= at;
                    break;
            }
            if (remark != null)
            {
                execution.Remark = remark.Length > 2000 ? remark[..2000] : remark;
            }
        }

        /// <summary>
        /// Khu vực giao (spec 10.2 plan "byArea") – CustomerDeliveryLocation / Customer không có cột khu vực (GAP-DLV-09, PROPOSED – BA/PO CONFIRM):
        /// <c>Customer.AreaId</c> nếu có; không có → quận / huyện / thị xã / thành phố tách từ địa chỉ điểm giao (phần cuối có tiền tố đó); không có → phần cuối địa chỉ;
        /// trống → "(chưa rõ khu vực)".
        /// </summary>
        public static string AreaOf(CustomerDeliveryLocation? location, Customer? customer)
        {
            if (customer?.AreaId is { } areaId && areaId != Guid.Empty)
            {
                return "AREA:" + areaId.ToString("N")[..8];
            }
            var parts = (location?.Address ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string[] districtPrefixes = ["quận", "q.", "huyện", "h.", "thị xã", "tx."];
            string[] cityPrefixes = ["thành phố", "tp.", "tp "];
            string? area = parts.LastOrDefault(p => districtPrefixes.Any(x => p.StartsWith(x, StringComparison.OrdinalIgnoreCase)))
                ?? parts.LastOrDefault(p => cityPrefixes.Any(x => p.StartsWith(x, StringComparison.OrdinalIgnoreCase)))
                ?? parts.LastOrDefault();
            return string.IsNullOrWhiteSpace(area) ? "(chưa rõ khu vực)" : area.Trim();
        }

        /// <summary>Lần đo nhiệt độ gần nhất: cấp chuyến (stopId null = xuất phát) hoặc cấp điểm dừng (bàn giao).</summary>
        public static Task<DeliveryEvent?> LatestTemperatureAsync(DatabaseContext db, Guid routeId, Guid? stopId)
            => db.DeliveryEvent.AsNoTracking()
                .Where(e => !e.IsDeleted && e.DeliveryRouteId == routeId && e.EventType == DeliveryCode.EventTemperature && e.TemperatureC != null
                    && (stopId == null ? e.DeliveryStopId == null : e.DeliveryStopId == stopId))
                .OrderByDescending(e => e.EventAt).ThenByDescending(e => e.CreatedDate).ThenBy(e => e.TemperatureC) // cùng giây (cột datetime2(0)) → lấy lần đo thấp nhất (an toàn)
                .FirstOrDefaultAsync();

        /// <summary>
        /// Ghi 1 lần đo nhiệt độ giao (BUSINESS_RULES §7): <c>TemperatureLog</c> MeasurementType DELIVERY (MinAllowedC = DeliveryTempMinC, IsWithinRange ở server)
        /// + <c>DeliveryEvent</c> TEMP_CHECK (chuyến / điểm / đơn giao, ExternalEventId = "TemperatureLog:&lt;Id&gt;" – GAP-DLV-01). Dưới ngưỡng bắt buộc hành động khắc phục.
        /// Trả lỗi nghiệp vụ hoặc null; <paramref name="within"/> = đạt ngưỡng.
        /// </summary>
        public static string? AddTemperature(IUnitOfWork uow, BusinessRulesOptions rules, ActorInfo actor, DateTime at, Guid routeId, Guid? stopId, Guid? deliveryOrderId,
            decimal temperature, string? corrective, string? deviceCode, string? evidenceUrl, List<string> warnings, out bool within)
        {
            decimal min = rules.DeliveryTempMinC;
            within = temperature >= min;
            corrective = Clean(corrective);
            if (!within && corrective == null)
            {
                return string.Format(ConstantHelper.Message.DeliveryTempCorrectiveRequired, Num(temperature), Num(min));
            }
            var log = new TemperatureLog
            {
                Id = Guid.NewGuid(),
                MeasurementType = DeliveryCode.DeliveryMeasurement,
                TemperatureC = temperature,
                MinAllowedC = min,
                IsWithinRange = within,
                MeasuredAt = at,
                DeviceCode = Clean(deviceCode),
                SourceChannel = DeliveryCode.SourceManual,
                RecordedBy = actor.UserId,
                CorrectiveAction = corrective,
                EvidenceUrl = Clean(evidenceUrl),
            };
            uow.TemperatureLogRepository.Add(log);
            uow.DeliveryEventRepository.Add(new DeliveryEvent
            {
                Id = Guid.NewGuid(),
                DeliveryRouteId = routeId,
                DeliveryStopId = stopId,
                DeliveryOrderId = deliveryOrderId,
                EventType = DeliveryCode.EventTemperature,
                EventAt = at,
                TemperatureC = temperature,
                PhotoUrl = Clean(evidenceUrl),
                Description = (stopId == null ? "Nhiệt độ xuất phát " : "Nhiệt độ bàn giao ") + Num(temperature) + " °C"
                    + (within ? string.Empty : " (dưới ngưỡng " + Num(min) + " °C) – khắc phục: " + corrective),
                RecordedBy = actor.UserId,
                SourceChannel = DeliveryCode.SourceManual,
                ExternalEventId = DeliveryCode.TemperatureLogRef + log.Id,
            });
            if (!within)
            {
                warnings.Add(string.Format(ConstantHelper.Message.DeliveryTempBelowWarning, Num(temperature), Num(min)));
            }
            return null;
        }

        public static void AddEvent(IUnitOfWork uow, ActorInfo actor, DateTime at, Guid routeId, Guid? stopId, Guid? deliveryOrderId, string type, string? description,
            decimal? latitude = null, decimal? longitude = null, string? photoUrl = null, decimal? quantity = null, string? externalEventId = null)
            => uow.DeliveryEventRepository.Add(new DeliveryEvent
            {
                Id = Guid.NewGuid(),
                DeliveryRouteId = routeId,
                DeliveryStopId = stopId,
                DeliveryOrderId = deliveryOrderId,
                EventType = type,
                EventAt = at,
                Latitude = latitude,
                Longitude = longitude,
                PhotoUrl = Clean(photoUrl),
                Description = Clean(description),
                RecordedBy = actor.UserId,
                SourceChannel = DeliveryCode.SourceManual,
                Quantity = quantity,
                ExternalEventId = externalEventId,
            });

        /// <summary>
        /// Ca của chuyến. GH-1.1: ca = <c>DeliveryOrder.ShiftId</c> của các đơn giao trên chuyến (chuyến của ca); chuyến cũ (đơn giao chưa có ca) → ca theo dòng đơn hàng như trước (GAP-DLV-04).
        /// </summary>
        public static async Task<List<Guid>> RouteShiftIdsAsync(DatabaseContext db, Guid routeId, BusinessRulesOptions rules)
        {
            var dos = await db.DeliveryOrder.AsNoTracking().Where(d => !d.IsDeleted && d.DeliveryRouteId == routeId).Select(d => new { d.OrderId, d.ShiftId }).ToListAsync();
            if (dos.Count != 0 && dos.All(d => d.ShiftId != null))
            {
                return [.. dos.Select(d => d.ShiftId!.Value).Distinct()];
            }
            return await OrderShiftIdsAsync(db, [.. dos.Select(d => d.OrderId)], rules);
        }

        /// <summary>
        /// Ca của các đơn (OrderLine.ShiftId). T17.1: dòng chưa gán ca thuộc ca mặc định <c>ProductionDefaultShiftCode</c> (cùng quy tắc ProductionPlan/Release);
        /// không có ca mặc định → bỏ qua (danh sách rỗng = mọi mẻ của ngày như T19).
        /// </summary>
        public static async Task<List<Guid>> OrderShiftIdsAsync(DatabaseContext db, IReadOnlyCollection<Guid> orderIds, BusinessRulesOptions rules)
        {
            var shiftIds = await db.OrderLine.AsNoTracking().Where(l => !l.IsDeleted && orderIds.Contains(l.OrderId))
                .Select(l => l.ShiftId).Distinct().ToListAsync();
            var result = shiftIds.Where(s => s != null).Select(s => s!.Value).ToList();
            if (shiftIds.Contains(null))
            {
                var fallback = await db.Shift.AsNoTracking().Where(s => s.Code == rules.ProductionDefaultShiftCode && !s.IsDeleted).Select(s => (Guid?)s.Id).FirstOrDefaultAsync();
                if (fallback != null && !result.Contains(fallback.Value))
                {
                    result.Add(fallback.Value);
                }
            }
            return result;
        }

        /// <summary>
        /// Mẻ nấu phục vụ chuyến: mẻ của lệnh SX thuộc kế hoạch ngày sản xuất = ngày giao, lệnh SX cùng ca với các đơn trên chuyến
        /// (đơn không gán ca / lệnh không có ca → lấy mọi mẻ của ngày). Đánh dấu đã lưu mẫu (SAMPLE_RETAINED).
        /// </summary>
        public static async Task<List<DeliveryBatchBriefModel>> BatchesAsync(DatabaseContext db, DateTime deliveryDate, IReadOnlyCollection<Guid> shiftIds, BusinessRulesOptions? rules = null)
        {
            DateTime date = deliveryDate.Date, next = date.AddDays(1);
            var planIds = await db.ProductionPlan.AsNoTracking().Where(p => !p.IsDeleted && p.ProductionDate >= date && p.ProductionDate < next).Select(p => p.Id).ToListAsync();
            var orders = await db.ProductionOrder.AsNoTracking().Where(o => !o.IsDeleted && planIds.Contains(o.ProductionPlanId) && o.Status != ProductionOrderStatus.Cancelled)
                .Select(o => new { o.Id, o.ShiftId }).ToListAsync();
            var orderIds = orders.Where(o => shiftIds.Count == 0 || o.ShiftId == null || shiftIds.Contains(o.ShiftId.Value)).Select(o => o.Id).ToList();
            var batches = await db.ProductionBatch.AsNoTracking().Where(b => !b.IsDeleted && orderIds.Contains(b.ProductionOrderId) && b.Status != ProductionBatchStatus.Cancelled).ToListAsync();
            if (batches.Count == 0)
            {
                return [];
            }
            var batchIds = batches.Select(b => b.Id).ToList();
            // UI-6.25 (D-106): lưu mẫu theo món × ca – lệnh SX đã có mẫu → mọi mẻ của lệnh đủ điều kiện xuất chuyến.
            var sampledOrders = await ProductionRules.OrderSamplesAsync(db, [.. batches.Select(b => b.ProductionOrderId).Distinct()]);
            var dishIds = batches.Select(b => b.DishId).Distinct().ToList();
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            // FIX-E2E-1.4 (#19): món "Chuẩn bị" không lưu mẫu – coi như đủ điều kiện lưu mẫu khi xuất chuyến.
            var prep = rules == null ? [] : await ProductionRules.PrepDishesAsync(db, rules, dishIds);
            // BE2.5: tiêu chí ATTP trọng yếu đang KHÔNG ĐẠT của mẻ (chặn xuất chuyến – D-54 d).
            var critical = await FoodSafetyRules.OpenCriticalFailuresAsync(db, batchIds);
            return [.. batches.Select(b => new DeliveryBatchBriefModel
            {
                Id = b.Id,
                BatchNumber = b.BatchNumber ?? b.BatchNo,
                DishName = dishes.GetValueOrDefault(b.DishId),
                Status = b.Status,
                StatusName = ProductionBatchStatus.Label(b.Status),
                SampleRetained = sampledOrders.ContainsKey(b.ProductionOrderId) || prep.Contains(b.DishId),
                OpenCriticalFailures = critical.GetValueOrDefault(b.Id) ?? [],
            }).OrderBy(b => b.BatchNumber, StringComparer.Ordinal)];
        }

        /// <summary>
        /// Điều kiện sản xuất trước khi xuất chuyến (PROPOSED – GAP-DLV-03; lưu mẫu: anh chốt 2026-11-16):
        /// có mẻ của ngày / ca, mọi mẻ đã Đóng gói / Không đạt (<c>DeliveryRequirePackedBatches</c>), mọi mẻ không bị loại đã lưu mẫu (<c>DeliveryRequireSampleRetained</c>).
        /// </summary>
        public static List<string> ProductionBlockers(List<DeliveryBatchBriefModel> batches, BusinessRulesOptions rules)
        {
            var blockers = new List<string>();
            if (rules.DeliveryRequirePackedBatches)
            {
                if (batches.Count == 0)
                {
                    blockers.Add(ConstantHelper.Message.BatchesNone);
                }
                var open = batches.Where(b => !ProductionBatchStatus.Closed.Contains(b.Status)).ToList();
                if (open.Count != 0)
                {
                    blockers.Add(string.Format(ConstantHelper.Message.BatchesNotPacked,
                        string.Join(", ", open.Select(b => $"{b.BatchNumber} ({b.StatusName})"))));
                }
            }
            if (rules.DeliveryRequireSampleRetained)
            {
                var noSample = batches.Where(b => b.Status != ProductionBatchStatus.Failed && !b.SampleRetained).ToList();
                if (noSample.Count != 0)
                {
                    blockers.Add(string.Format(ConstantHelper.Message.BatchesNoSample, string.Join(", ", noSample.Select(b => b.BatchNumber))));
                }
            }
            if (rules.CriticalFailHoldsBatchNow)
            {
                var failing = batches.Where(b => b.Status != ProductionBatchStatus.Failed && b.OpenCriticalFailures.Count != 0).ToList();
                if (failing.Count != 0)
                {
                    blockers.Add(string.Format(ConstantHelper.Message.BatchesCriticalFailOpen,
                        string.Join("; ", failing.Select(b => b.BatchNumber + " (" + string.Join(", ", b.OpenCriticalFailures) + ")"))));
                }
            }
            return blockers;
        }

        /// <summary>GV-1.5: chuyến đã được cho "Xếp có điều kiện" (ghi chú trong mô tả chuyến khi Xếp lên xe thiếu món).</summary>
        public static bool IsConditionalLoad(DeliveryRoute route) => route.Description?.Contains(ConditionalLoadMark, StringComparison.Ordinal) == true;

        public const string ConditionalLoadMark = "Xếp có điều kiện";

        /// <summary>GV-3 (GAP-GV-03): số suất xe chở được = Capacity (kg) ÷ DeliveryKgPerMeal; cấu hình 0 → Capacity là số suất (như trước). Không có sức chở → null.</summary>
        public static decimal? MealCapacity(decimal? capacity, BusinessRulesOptions rules)
            => capacity is > 0 ? (rules.DeliveryKgPerMeal > 0 ? Math.Floor(capacity.Value / rules.DeliveryKgPerMeal) : capacity.Value) : null;

        /// <summary>GV-3 (GAP-GV-03): tọa độ máy gửi lên – chỉ nhận cặp hợp lệ trong khung Việt Nam (gồm Hoàng Sa, Trường Sa), không thì bỏ (không chặn thao tác).</summary>
        public static (decimal? Lat, decimal? Lng) Gps(decimal? lat, decimal? lng)
            => lat is { } a && lng is { } b && a >= 8m && a <= 23.5m && b >= 102m && b <= 117.5m ? (Math.Round(a, 7), Math.Round(b, 7)) : (null, null);

        /// <summary>Khoảng cách đường chim bay (m) – haversine (như chấm công GPS).</summary>
        public static double DistanceMeters(decimal lat1, decimal lng1, decimal lat2, decimal lng2)
        {
            const double R = 6371000d;
            double r(decimal x) => (double)x * Math.PI / 180d;
            double dp = r(lat2 - lat1), dl = r(lng2 - lng1);
            double a = Math.Sin(dp / 2) * Math.Sin(dp / 2) + Math.Cos(r(lat1)) * Math.Cos(r(lat2)) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
            return 2 * R * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        /// <summary>
        /// GV-1.7 (D-213 e): nhãn "Đơn đổi a → b" còn mở của từng đơn giao – sự kiện ORDER_CHANGED mới nhất chưa có ORDER_KEEP / ORDER_ACK sau nó.
        /// </summary>
        public static async Task<Dictionary<Guid, string>> OrderChangeLabelsAsync(DatabaseContext db, IReadOnlyCollection<Guid> deliveryOrderIds)
        {
            if (deliveryOrderIds.Count == 0)
            {
                return [];
            }
            var rows = await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && e.DeliveryOrderId != null && deliveryOrderIds.Contains(e.DeliveryOrderId.Value)
                && (e.EventType == DeliveryCode.EventOrderChanged || e.EventType == DeliveryCode.EventOrderKeep || e.EventType == DeliveryCode.EventOrderAck))
                .Select(e => new { DeliveryOrderId = e.DeliveryOrderId!.Value, e.EventType, e.EventAt, e.CreatedDate, e.Description }).ToListAsync();
            return rows.GroupBy(r => r.DeliveryOrderId)
                .Select(g => g.OrderByDescending(r => r.EventAt).ThenByDescending(r => r.CreatedDate).First())
                .Where(r => r.EventType == DeliveryCode.EventOrderChanged && r.Description != null)
                .ToDictionary(r => r.DeliveryOrderId, r => r.Description!);
        }

        /// <summary>GV-1.1: chuyến đã có sự kiện nhận suất (PICKED) sau lần xếp xe cuối.</summary>
        public static async Task<bool> IsPickedAsync(DatabaseContext db, Guid routeId)
        {
            var events = await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && e.DeliveryRouteId == routeId
                && (e.EventType == DeliveryCode.EventLoaded || e.EventType == DeliveryCode.EventPicked)).ToListAsync();
            return DeliveryRouteService.IsPicked(events);
        }

        /// <summary>Điều kiện xuất phát đầy đủ: sản xuất + nhiệt độ xuất phát gần nhất ≥ DeliveryTempMinC.</summary>
        public static async Task<List<string>> DispatchBlockersAsync(DatabaseContext db, DeliveryRoute route, BusinessRulesOptions rules)
        {
            var batches = await BatchesAsync(db, route.DeliveryDate, await RouteShiftIdsAsync(db, route.Id, rules), rules);
            if (IsConditionalLoad(route))
            {
                // GV-1.5 (D-213 o, sửa LOG4-E19-1): chuyến được xếp thiếu món → chỉ xét mẻ của các món CÓ TRÊN XE (lệnh chia suất đã chia của các đơn trên chuyến);
                // không đòi đủ mẻ của cả ca. Lưu mẫu + 60 °C vẫn chặn như cũ.
                var saleOrderIds = await db.DeliveryOrder.AsNoTracking().Where(d => !d.IsDeleted && d.DeliveryRouteId == route.Id && d.Status != DeliveryOrderStatus.Cancelled)
                    .Select(d => d.OrderId).Distinct().ToListAsync();
                var onTruck = (await db.PackingOrder.AsNoTracking().Where(p => !p.IsDeleted && p.OrderId != null && saleOrderIds.Contains(p.OrderId.Value) && p.Status == PackingOrderStatus.Packed)
                    .Select(p => p.ProductionBatchId).Distinct().ToListAsync()).ToHashSet();
                // Chưa có lệnh chia suất nào đã chia (luồng cũ không qua Chia suất) → không biết món nào trên xe: giữ cách xét cũ (mọi mẻ của ca).
                if (onTruck.Count != 0)
                {
                    batches = [.. batches.Where(b => onTruck.Contains(b.Id))];
                }
            }
            var blockers = ProductionBlockers(batches, rules);
            if (rules.DeliveryRequireLoading)
            {
                // BE2.1 (spec 10.2 dispatch): mọi đơn giao còn hiệu lực trên chuyến phải đã xếp lên xe (DeliveryLoading Loaded).
                var stopOrderIds = await db.DeliveryStop.AsNoTracking().Where(s => !s.IsDeleted && s.DeliveryRouteId == route.Id && s.DeliveryOrderId != null)
                    .Select(s => s.DeliveryOrderId!.Value).ToListAsync();
                var open = await db.DeliveryOrder.AsNoTracking()
                    .Where(d => !d.IsDeleted && stopOrderIds.Contains(d.Id) && d.Status == DeliveryOrderStatus.Planned).ToListAsync();
                var openIds = open.Select(d => d.Id).ToList();
                var loaded = await db.DeliveryLoading.AsNoTracking()
                    .Where(l => !l.IsDeleted && openIds.Contains(l.DeliveryOrderId) && l.Status == DeliveryLoadingStatus.Loaded).Select(l => l.DeliveryOrderId).ToListAsync();
                var notLoaded = open.Where(d => !loaded.Contains(d.Id)).Select(d => d.DeliveryNumber ?? d.DeliveryNo ?? d.Id.ToString("N")[..8]).OrderBy(x => x, StringComparer.Ordinal).ToList();
                if (notLoaded.Count != 0)
                {
                    blockers.Add(string.Format(ConstantHelper.Message.RouteNotLoaded, string.Join(", ", notLoaded)));
                }
            }
            // GV-1.1 (D-213 f): xếp xong phải có bước tài xế nhận suất (đếm số trên xe) mới xuất bến.
            if (route.Status == DeliveryRouteStatus.Loading && !await IsPickedAsync(db, route.Id))
            {
                blockers.Add(ConstantHelper.Message.RouteNotPicked);
            }
            var temp = await LatestTemperatureAsync(db, route.Id, null);
            if (temp == null)
            {
                blockers.Add(string.Format(ConstantHelper.Message.DepartureTempMissing, Num(rules.DeliveryTempMinC)));
            }
            else if (temp.TemperatureC < rules.DeliveryTempMinC)
            {
                blockers.Add(string.Format(ConstantHelper.Message.DepartureTempBelow, Num(temp.TemperatureC!.Value), Num(rules.DeliveryTempMinC)));
            }
            return blockers;
        }

        /// <summary>Hạn xử lý phản ánh = lúc nhận + số giờ theo mức độ (BusinessRules:ComplaintSlaHours, không phân biệt hoa / thường; không có → MEDIUM).</summary>
        public static DateTime SlaDue(DateTime receivedAt, string severity, BusinessRulesOptions rules)
        {
            var hours = new Dictionary<string, int>(rules.ComplaintSlaHours, StringComparer.OrdinalIgnoreCase);
            int h = hours.TryGetValue(severity, out int v) ? v : hours.GetValueOrDefault("MEDIUM", 24);
            return receivedAt.AddHours(h);
        }

        /// <summary>
        /// Tạo phản ánh <c>PA-yyMMdd-NNNN</c> (T11, trong transaction đang mở) + lịch sử CREATED. Không lưu (service gọi CommitAsync).
        /// </summary>
        public static async Task<CustomerComplaint> NewComplaintAsync(IUnitOfWork uow, IDocumentNumberService numbers, BusinessRulesOptions rules, ActorInfo actor,
            DateTime receivedAt, Guid customerId, Guid? orderId, Guid? deliveryOrderId, Guid? routeId, string? sourceChannel, string? categoryCode, string severity, string description)
        {
            var complaint = new CustomerComplaint
            {
                Id = Guid.NewGuid(),
                ComplaintNo = await numbers.NextAsync(DocumentKind.Complaint, receivedAt),
                CustomerId = customerId,
                OrderId = orderId,
                DeliveryOrderId = deliveryOrderId,
                DeliveryRouteId = routeId,
                SourceChannel = Clean(sourceChannel)?.ToUpperInvariant(),
                CategoryCode = Clean(categoryCode)?.ToUpperInvariant(),
                Severity = severity,
                Description = description,
                ReceivedAt = receivedAt,
                SlaDueAt = SlaDue(receivedAt, severity, rules),
                ComplaintStatus = ComplaintStatus.Open,
            };
            uow.CustomerComplaintRepository.Add(complaint);
            AddHistory(uow, actor, receivedAt, complaint.Id, DeliveryCode.ComplaintCreated, null, ComplaintStatus.Open, description.Length > 2000 ? description[..2000] : description);
            return complaint;
        }

        public static void AddHistory(IUnitOfWork uow, ActorInfo actor, DateTime at, Guid complaintId, string eventType, string? oldStatus, string? newStatus, string? comment)
            => uow.ComplaintHistoryRepository.Add(new ComplaintHistory
            {
                Id = Guid.NewGuid(),
                ComplaintId = complaintId,
                EventType = eventType,
                OldStatus = oldStatus,
                NewStatus = newStatus,
                Comment = Clean(comment),
                EventAt = at,
                ActorId = actor.UserId,
            });

        /// <summary>Chi tiết chuyến (xe, tài xế, điểm dừng + POD, sự kiện, mẻ của ngày / ca, điều kiện xuất phát, thao tác được phép).</summary>
        public static async Task<DeliveryRouteDetailModel?> RouteDetailAsync(DatabaseContext db, Guid routeId, BusinessRulesOptions rules)
        {
            var route = await db.DeliveryRoute.AsNoTracking().FirstOrDefaultAsync(r => r.Id == routeId && !r.IsDeleted);
            if (route == null)
            {
                return null;
            }
            return (await RouteDetailsAsync(db, [route], rules, withBatches: true)).Single();
        }

        public static async Task<List<DeliveryRouteDetailModel>> RouteDetailsAsync(DatabaseContext db, List<DeliveryRoute> routes, BusinessRulesOptions rules, bool withBatches)
        {
            var routeIds = routes.Select(r => r.Id).ToList();
            var stops = await db.DeliveryStop.AsNoTracking().Where(s => !s.IsDeleted && routeIds.Contains(s.DeliveryRouteId)).ToListAsync();
            var deliveryOrderIds = stops.Where(s => s.DeliveryOrderId != null).Select(s => s.DeliveryOrderId!.Value).ToList();
            var deliveryOrders = await db.DeliveryOrder.AsNoTracking().Where(d => deliveryOrderIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id);
            var orderIds = deliveryOrders.Values.Select(d => d.OrderId).Distinct().ToList();
            var orders = await db.Order.AsNoTracking().Where(o => orderIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
            var customerIds = stops.Where(s => s.CustomerId != null).Select(s => s.CustomerId!.Value).Distinct().ToList();
            var customers = await db.Customer.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.DisplayName ?? c.Name);
            var locationIds = stops.Where(s => s.DeliveryLocationId != null).Select(s => s.DeliveryLocationId!.Value).Distinct().ToList();
            var locations = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locationIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
            var pods = await db.ProofOfDelivery.AsNoTracking().Where(p => !p.IsDeleted && deliveryOrderIds.Contains(p.DeliveryOrderId)).ToListAsync();
            var events = await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && routeIds.Contains(e.DeliveryRouteId)).OrderBy(e => e.EventAt).ThenBy(e => e.CreatedDate).ToListAsync();
            var vehicleIds = routes.Where(r => r.VehicleId != null).Select(r => r.VehicleId!.Value).ToList();
            var vehicles = await db.Vehicle.AsNoTracking().Where(v => vehicleIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id);
            var driverIds = routes.Where(r => r.DriverId != null).Select(r => r.DriverId!.Value).ToList();
            var drivers = await db.Employee.AsNoTracking().Where(e => driverIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.FullName);
            // BE2.1: xếp hàng lên xe + trạng thái thực hiện giao theo đơn giao.
            var loadings = await db.DeliveryLoading.AsNoTracking()
                .Where(l => !l.IsDeleted && deliveryOrderIds.Contains(l.DeliveryOrderId) && l.Status == DeliveryLoadingStatus.Loaded).ToListAsync();
            var executions = await db.DeliveryExecution.AsNoTracking().Where(e => !e.IsDeleted && deliveryOrderIds.Contains(e.DeliveryOrderId)).ToListAsync();

            var result = new List<DeliveryRouteDetailModel>();
            foreach (var route in routes)
            {
                var vehicle = route.VehicleId is { } vid ? vehicles.GetValueOrDefault(vid) : null;
                var routeEvents = events.Where(e => e.DeliveryRouteId == route.Id).ToList();
                var departure = routeEvents.Where(e => e.EventType == DeliveryCode.EventTemperature && e.DeliveryStopId == null && e.TemperatureC != null).LastOrDefault();
                var detail = new DeliveryRouteDetailModel
                {
                    Route = route,
                    StatusName = DeliveryRouteStatus.Label(route.Status),
                    VehicleCode = vehicle?.Code,
                    LicensePlate = vehicle?.LicensePlate,
                    Capacity = MealCapacity(vehicle?.Capacity, rules), // GV-3: sức chở quy ra suất
                    DriverName = route.DriverId is { } did ? drivers.GetValueOrDefault(did) : null,
                    DeliveryTempMinC = rules.DeliveryTempMinC,
                    DepartureTemperatureC = departure?.TemperatureC,
                    ListEvent = routeEvents,
                };
                foreach (var stop in stops.Where(s => s.DeliveryRouteId == route.Id).OrderBy(s => s.SequenceNo))
                {
                    var deliveryOrder = stop.DeliveryOrderId is { } doid ? deliveryOrders.GetValueOrDefault(doid) : null;
                    var order = deliveryOrder == null ? null : orders.GetValueOrDefault(deliveryOrder.OrderId);
                    var location = stop.DeliveryLocationId is { } lid ? locations.GetValueOrDefault(lid) : null;
                    var handover = routeEvents.Where(e => e.EventType == DeliveryCode.EventTemperature && e.DeliveryStopId == stop.Id && e.TemperatureC != null).LastOrDefault();
                    bool open = route.Status == DeliveryRouteStatus.InTransit && !DeliveryStopStatus.Closed.Contains(stop.StopStatus);
                    detail.ListStop.Add(new DeliveryStopDetailModel
                    {
                        Id = stop.Id,
                        SequenceNo = stop.SequenceNo,
                        StopStatus = stop.StopStatus,
                        StatusName = DeliveryStopStatus.Label(stop.StopStatus),
                        CustomerId = stop.CustomerId,
                        CustomerName = stop.CustomerId is { } cid ? customers.GetValueOrDefault(cid) : null,
                        DeliveryLocationId = stop.DeliveryLocationId,
                        LocationName = location?.Name,
                        Address = location?.Address,
                        Latitude = location?.Latitude,
                        Longitude = location?.Longitude,
                        OrderId = order?.Id,
                        OrderNumber = order?.OrderNumber ?? order?.OrderNo,
                        DeliveryOrderId = deliveryOrder?.Id,
                        DeliveryNumber = deliveryOrder?.DeliveryNumber ?? deliveryOrder?.DeliveryNo,
                        PlannedArrival = stop.PlannedArrival,
                        ActualArrival = stop.ActualArrival,
                        PlannedMealQty = stop.PlannedMealQty,
                        DeliveredMealQty = stop.DeliveredMealQty,
                        ShortageQty = stop.ShortageQty,
                        HandoverTemperatureC = handover?.TemperatureC,
                        Pod = deliveryOrder == null ? null : pods.Where(p => p.DeliveryOrderId == deliveryOrder.Id).OrderByDescending(p => p.ConfirmedAt).FirstOrDefault(),
                        LoadedQty = deliveryOrder == null ? null : loadings.Where(l => l.DeliveryOrderId == deliveryOrder.Id && l.DeliveryRouteId == route.Id).OrderByDescending(l => l.LoadingTime).FirstOrDefault()?.LoadedQty,
                        ExecutionStatus = deliveryOrder == null ? null
                            : executions.Where(e => e.DeliveryOrderId == deliveryOrder.Id).OrderByDescending(e => e.CreatedDate).FirstOrDefault()?.Status ?? DeliveryExecutionStatus.Ready,
                        Note = stop.Note,
                        AllowedActions = !open ? []
                            : stop.StopStatus == DeliveryStopStatus.Planned ? ["arrive", "recordTemperature", "deliver", "fail"]
                            : ["recordTemperature", "deliver", "fail"],
                    });
                }
                detail.LoadMeals = detail.ListStop.Sum(s => s.PlannedMealQty ?? 0m);
                detail.LoadPercent = MealCapacity(vehicle?.Capacity, rules) is { } mc ? Math.Round(detail.LoadMeals / mc * 100m, 2, MidpointRounding.AwayFromZero) : null;
                bool planning = route.Status is DeliveryRouteStatus.Planned or DeliveryRouteStatus.Loading;
                if (withBatches)
                {
                    var shiftIds = await RouteShiftIdsAsync(db, route.Id, rules);
                    detail.ListBatch = await BatchesAsync(db, route.DeliveryDate, shiftIds, rules);
                    if (planning)
                    {
                        detail.ListBlocker = await DispatchBlockersAsync(db, route, rules);
                    }
                }
                // BE2.1: thêm load (xếp hàng lên xe), updateStops (đổi thứ tự điểm). Bắt buộc xếp hàng → Kế hoạch không có dispatch.
                detail.AllowedActions = route.Status switch
                {
                    DeliveryRouteStatus.Planned => rules.DeliveryRequireLoading
                        ? ["recordTemperature", "load", "updateStops", "update", "delete", "exportDeliveryNote"]
                        : ["recordTemperature", "load", "dispatch", "updateStops", "update", "delete", "exportDeliveryNote"],
                    DeliveryRouteStatus.Loading => ["recordTemperature", "load", "pick", "dispatch", "exportDeliveryNote"],
                    // GV-1: kết thúc chuyến lúc nào cũng được; thu khay / cập nhật lại số cả khi chuyến đã Hoàn thành (chỉ còn chờ khay).
                    DeliveryRouteStatus.InTransit => ["finish", "collectTrays", "correct", "exportDeliveryNote"],
                    DeliveryRouteStatus.Completed => ["collectTrays", "correct", "exportDeliveryNote"],
                    _ => ["exportDeliveryNote"],
                };
                result.Add(detail);
            }
            return result;
        }

        /// <summary>
        /// Mẫu in "Biên bản giao hàng / phiếu chuyến" (.xlsx): tên pháp nhân, số chuyến, ngày, xe, tài xế, nhiệt độ xuất phát; bảng điểm dừng (khách, điểm giao, địa chỉ, đơn,
        /// suất kế hoạch, giờ dự kiến, nhiệt độ bàn giao, suất giao / nhận, người nhận, ký nhận). Bố cục PROPOSED (chưa có mẫu thật – GAP-DLV-07).
        /// </summary>
        public static byte[] BuildDeliveryNote(string? companyName, DeliveryRouteDetailModel detail)
        {
            const string brand = "#91AF42";
            const int lastCol = 12;
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Bien ban giao hang");
            ws.Cell(1, 1).Value = companyName ?? "DELICARE";
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Range(3, 1, 3, lastCol).Merge().Value = "BIÊN BẢN GIAO HÀNG – PHIẾU CHUYẾN";
            ws.Range(3, 1, 3, lastCol).Style.Font.SetBold().Font.SetFontSize(16).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            var route = detail.Route;
            ws.Range(4, 1, 4, lastCol).Merge().Value = $"Chuyến {RouteNumber(route)} – ngày {route.DeliveryDate:dd/MM/yyyy}";
            ws.Range(4, 1, 4, lastCol).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Font.SetItalic();
            ws.Cell(5, 1).Value = "Xe:";
            ws.Cell(5, 2).Value = string.Join(" – ", new[] { detail.VehicleCode, detail.LicensePlate }.Where(x => !string.IsNullOrEmpty(x)));
            ws.Cell(5, 5).Value = "Tài xế:";
            ws.Cell(5, 6).Value = detail.DriverName ?? string.Empty;
            ws.Cell(5, 9).Value = "Nhiệt độ xuất phát (°C):";
            if (detail.DepartureTemperatureC != null)
            {
                ws.Cell(5, 11).Value = detail.DepartureTemperatureC.Value;
            }
            string[] heads = ["STT", "Khách hàng", "Điểm giao", "Địa chỉ", "Đơn hàng", "Suất kế hoạch", "Giờ dự kiến", "Nhiệt độ bàn giao (°C)", "Suất giao", "Suất nhận", "Người nhận", "Ký nhận"];
            int head = 7;
            for (int i = 0; i < heads.Length; i++)
            {
                ws.Cell(head, i + 1).Value = heads[i];
            }
            ws.Range(head, 1, head, lastCol).Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(XLColor.FromHtml(brand))
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Alignment.SetWrapText(true);
            int row = head;
            foreach (var stop in detail.ListStop)
            {
                row++;
                ws.Cell(row, 1).Value = stop.SequenceNo;
                ws.Cell(row, 2).Value = stop.CustomerName ?? string.Empty;
                ws.Cell(row, 3).Value = stop.LocationName ?? string.Empty;
                ws.Cell(row, 4).Value = stop.Address ?? string.Empty;
                ws.Cell(row, 5).Value = stop.OrderNumber ?? string.Empty;
                ws.Cell(row, 6).Value = stop.PlannedMealQty ?? 0m;
                ws.Cell(row, 7).Value = stop.PlannedArrival?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? string.Empty;
                if (stop.HandoverTemperatureC != null)
                {
                    ws.Cell(row, 8).Value = stop.HandoverTemperatureC.Value;
                }
                if (stop.Pod != null)
                {
                    ws.Cell(row, 9).Value = stop.Pod.DeliveredQuantity ?? 0m;
                    ws.Cell(row, 10).Value = stop.Pod.AcceptedQuantity ?? 0m;
                    ws.Cell(row, 11).Value = stop.Pod.ReceiverName ?? string.Empty;
                }
            }
            row++;
            ws.Cell(row, 5).Value = "Tổng";
            ws.Cell(row, 5).Style.Font.Bold = true;
            ws.Cell(row, 6).Value = detail.LoadMeals;
            ws.Range(head, 1, row, lastCol).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetInsideBorder(XLBorderStyleValues.Thin);
            row += 2;
            ws.Cell(row, 2).Value = "Điều phối";
            ws.Cell(row, 6).Value = "Tài xế";
            ws.Cell(row, 10).Value = "Đại diện khách hàng";
            ws.Range(row, 1, row, lastCol).Style.Font.Bold = true;
            ws.Columns(1, lastCol).AdjustToContents(8.0, 40.0);
            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            return stream.ToArray();
        }
    }
}

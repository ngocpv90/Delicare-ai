using AppDelicare.Data.Share;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.35 (D-116) → GV-1 (D-213): thu khay tại điểm giao (cùng lúc giao suất hoặc riêng – DeliveryStop/CollectTrays) + dữ liệu form bàn giao.
    /// Khay tính theo điểm giao; thu một phần / nhiều lần không làm mất phần còn lại.
    /// </summary>
    public partial class DeliveryStopService
    {
        private string TypeLabel(string? code) => PackagingTypeCatalog.Label(_unitOfWork.DbContext, _services.GetRequiredService<IOptions<ReferenceListsOptions>>().Value, code); // PKG-FEE

        /// <summary>
        /// GV-1.2 / 1.3 (D-213 g, k): thu khay tại ĐIỂM GIAO của <paramref name="current"/> trong giao dịch đang mở; trả lỗi (tiếng Việt) → không ghi gì.
        /// Số thu ≤ khay còn ở điểm (kỳ trước + bữa vừa giao, theo <c>PackagingLedger.DeliveryLocationId</c>). Trừ dần vào phiếu Chờ thu hồi cũ nhất cùng điểm × loại;
        /// thu một phần → phần còn lại tách thành phiếu Chờ thu hồi mới (giữ ngày gốc – vẫn tính quá hạn). Khay ngoài phiếu → phiếu Đã thu hồi riêng để vào Vệ sinh khay.
        /// Sổ bao bì IN ghi chuyến của người thu (<paramref name="collectorRouteId"/>). Trả tổng số đã thu.
        /// </summary>
        private async Task<(string? Error, int Total)> ApplyReturnsAsync(DatabaseContext db, DeliveryOrder current, Guid collectorRouteId, ActorInfo actor, DateTime now,
            List<DeliveryReturnItem> items, List<string> warnings, string context)
        {
            Guid? locationId = current.CustomerDeliveryLocationId ?? current.DeliveryLocationId;
            var atLocation = await PackagingRules.AtLocationAsync(db, current.CustomerId, locationId);
            int total = 0;
            foreach (var item in items.Where(i => i.ReturnedQty > 0 || i.DamagedQty > 0))
            {
                string type = DeliveryRules.Clean(item.PackagingType) ?? await PackagingRules.DefaultTypeAsync(db, current.OrderId, _rules);
                if (item.ReturnedQty <= 0 || item.DamagedQty < 0 || item.DamagedQty > item.ReturnedQty)
                {
                    return (ConstantHelper.Message.ContainerQuantityInvalid, 0);
                }
                decimal before = atLocation.GetValueOrDefault(type);
                if (item.ReturnedQty > before)
                {
                    string? place = locationId is { } l ? await db.CustomerDeliveryLocation.AsNoTracking().Where(x => x.Id == l).Select(x => x.Name).FirstOrDefaultAsync() : null;
                    return (string.Format(ConstantHelper.Message.TrayOverLocation, place ?? "(chưa rõ điểm giao)", PackagingRules.Num(Math.Max(0, before)), TypeLabel(type), item.ReturnedQty), 0);
                }
                atLocation[type] = before - item.ReturnedQty;
                // Phiếu của đơn giao cũ chưa ghi điểm: khách chỉ có một điểm giao → thuộc điểm đó.
                bool onlyLocation = locationId is { } ol && (await PackagingRules.SingleLocationsAsync(db, [current.CustomerId])).GetValueOrDefault(current.CustomerId) == ol;
                var open = (await (from c in db.ContainerReturn.AsNoTracking()
                                   join d in db.DeliveryOrder.AsNoTracking() on c.DeliveryOrderId equals d.Id
                                   where !c.IsDeleted && c.CustomerId == current.CustomerId && c.Status == ContainerReturnStatus.Expected
                                         && ((d.CustomerDeliveryLocationId ?? d.DeliveryLocationId) == locationId
                                             || (onlyLocation && d.CustomerDeliveryLocationId == null && d.DeliveryLocationId == null))
                                   select new { c.Id, c.ReturnDate, c.PackagingType, c.ExpectedQuantity, Delivery = d }).ToListAsync())
                    .Where(x => string.Equals(x.PackagingType ?? _rules.PackagingDefaultType, type, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(x => x.ReturnDate).ToList();
                int remaining = item.ReturnedQty, damagedLeft = item.DamagedQty;
                foreach (var x in open)
                {
                    if (remaining <= 0)
                    {
                        break;
                    }
                    int take = Math.Min(remaining, x.ExpectedQuantity), dmg = Math.Min(damagedLeft, take);
                    remaining -= take;
                    damagedLeft -= dmg;
                    var cr = _unitOfWork.ContainerReturnRepository.GetSingle(c => c.Id == x.Id)!;
                    if (take < x.ExpectedQuantity)
                    {
                        // D-213 k: thu một phần – phần còn lại vẫn theo dõi quá hạn (phiếu Chờ thu hồi mới, cùng đơn giao, cùng ngày gốc).
                        _unitOfWork.ContainerReturnRepository.Add(new ContainerReturn
                        {
                            Id = Guid.NewGuid(), DeliveryOrderId = cr.DeliveryOrderId, CustomerId = cr.CustomerId, ReturnDate = cr.ReturnDate, PackagingType = cr.PackagingType,
                            ExpectedQuantity = x.ExpectedQuantity - take, Status = ContainerReturnStatus.Expected, Note = "Phần còn lại sau lần thu " + ProductionRules.Time(now),
                        });
                        cr.ExpectedQuantity = take;
                    }
                    cr.ReturnedQuantity = take;
                    cr.DamagedQuantity = dmg;
                    cr.Quantity = take;
                    cr.ReturnDate = now;
                    cr.Status = ContainerReturnStatus.Returned;
                    _unitOfWork.ContainerReturnRepository.Update(cr);
                    string number = x.Delivery.DeliveryNumber ?? x.Delivery.DeliveryNo ?? string.Empty;
                    AddIn(type, take - dmg, x.Delivery, PackagingCondition.Good, $"Thu khay {context} – phiếu đơn giao {number}");
                    AddIn(type, dmg, x.Delivery, PackagingCondition.Damaged, $"Thu khay {context} – hỏng");
                }
                if (remaining > 0)
                {
                    // Khay ở điểm không thuộc phiếu Chờ thu hồi nào (tồn cũ) – ghi sổ theo đơn giao hiện tại + phiếu Đã thu hồi để bếp kiểm và vệ sinh (D-213 k).
                    int dmg = Math.Min(damagedLeft, remaining);
                    AddIn(type, remaining - dmg, current, PackagingCondition.Good, $"Thu khay {context} (ngoài phiếu)");
                    AddIn(type, dmg, current, PackagingCondition.Damaged, $"Thu khay {context} (ngoài phiếu) – hỏng");
                    _unitOfWork.ContainerReturnRepository.Add(new ContainerReturn
                    {
                        Id = Guid.NewGuid(), DeliveryOrderId = current.Id, CustomerId = current.CustomerId, ReturnDate = now, PackagingType = type, ExpectedQuantity = 0,
                        ReturnedQuantity = remaining, DamagedQuantity = dmg, Quantity = remaining, Status = ContainerReturnStatus.Returned, Note = "Thu khay ngoài phiếu",
                    });
                }
                total += item.ReturnedQty;
                warnings.Add(string.Format(ConstantHelper.Message.HandoverTraysReturned, item.ReturnedQty, TypeLabel(type), item.DamagedQty));
            }
            return (null, total);

            void AddIn(string type, int qty, DeliveryOrder delivery, string condition, string note)
            {
                if (qty > 0)
                {
                    var row = PackagingRules.Add(_unitOfWork, actor, now, PackagingTransactionType.In, type, qty, delivery, null, condition, note);
                    row.DeliveryRouteId = collectorRouteId;
                }
            }
        }

        /// <summary>Form bàn giao / thu khay: số kế hoạch, số đã nhận lên xe, danh bạ của điểm, khay còn ở ĐIỂM GIAO theo loại (GV-1.3).</summary>
        public async Task<IResult<StopHandoverModel>> GetHandover(Guid id)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var stop = await db.DeliveryStop.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted);
                var d = stop?.DeliveryOrderId is { } did ? await db.DeliveryOrder.AsNoTracking().FirstOrDefaultAsync(x => x.Id == did) : null;
                if (stop == null || d == null)
                {
                    return Result<StopHandoverModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                Guid? locationId = d.CustomerDeliveryLocationId ?? d.DeliveryLocationId;
                var loc = locationId is { } lid ? await db.CustomerDeliveryLocation.AsNoTracking().FirstOrDefaultAsync(l => l.Id == lid) : null;
                var customer = await db.Customer.AsNoTracking().FirstOrDefaultAsync(c => c.Id == d.CustomerId);
                var atLocation = await PackagingRules.AtLocationAsync(db, d.CustomerId, locationId);
                string defaultType = await PackagingRules.DefaultTypeAsync(db, d.OrderId, _rules);
                var loaded = await db.DeliveryLoading.AsNoTracking().Where(l => !l.IsDeleted && l.DeliveryOrderId == d.Id && l.Status == DeliveryLoadingStatus.Loaded)
                    .OrderByDescending(l => l.LoadingTime).Select(l => l.LoadedQty).FirstOrDefaultAsync();
                // A17: người nhận chọn từ danh bạ của điểm giao – liên hệ của điểm + người đã nhận ở điểm này trước đây.
                var receivers = await (from p in db.ProofOfDelivery.AsNoTracking()
                                       join o in db.DeliveryOrder.AsNoTracking() on p.DeliveryOrderId equals o.Id
                                       where !p.IsDeleted && p.ReceiverName != null && (o.CustomerDeliveryLocationId ?? o.DeliveryLocationId) == locationId && o.CustomerId == d.CustomerId
                                       orderby p.ConfirmedAt descending
                                       select p.ReceiverName).Take(20).ToListAsync();
                var model = new StopHandoverModel
                {
                    StopId = stop.Id, DeliveryOrderId = d.Id, DeliveryNumber = d.DeliveryNumber,
                    OrderNumber = await db.Order.AsNoTracking().Where(o => o.Id == d.OrderId).Select(o => o.OrderNumber).FirstOrDefaultAsync(),
                    CustomerName = customer?.DisplayName ?? customer?.Name, LocationName = loc?.Name, PlannedMeals = stop.PlannedMealQty ?? d.MealQuantity ?? 0m,
                    LoadedMeals = loaded, ContactName = loc?.ContactName, ContactPhone = loc?.ContactPhone, DefaultPackagingType = defaultType,
                    TempMinC = _rules.DeliveryTempMinC, PackagingUnitsPerMeal = _rules.PackagingOutOnDelivery ? PackagingRules.UnitsPerMeal(_rules, defaultType) : 0m,
                    ListReceiver = [.. new[] { loc?.ContactName }.Concat(receivers).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()).Distinct(StringComparer.CurrentCultureIgnoreCase).Take(10)],
                    ListTray = [.. atLocation.Where(t => t.Value > 0).Select(t => new StopTrayModel { PackagingType = t.Key, Label = TypeLabel(t.Key), AtCustomer = t.Value })],
                    OrderChange = (await DeliveryRules.OrderChangeLabelsAsync(db, [d.Id])).GetValueOrDefault(d.Id),
                };
                return Result<StopHandoverModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetHandover: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Giao thất bại → tin bot cho điều phối (một tin / điểm) – điểm hiện ở cột "Cần giao lại".</summary>
        private async Task NotifyFailedAsync(DeliveryStop stop, DeliveryRoute route, string reason)
        {
            try
            {
                await BusinessNotifier.ToMenusAsync(_notifications, _unitOfWork.DbContext, NotificationCatalog.RouteReady, ["#/log-route"],
                    new { title = $"Giao thất bại – chuyến {DeliveryRules.RouteNumber(route)} điểm #{stop.SequenceNo}", detail = $"{reason}. Điểm ở tab \"Cần giao lại\" của Giao hàng hôm nay – gán chuyến cùng ca" },
                    $"{NotificationCatalog.RouteReady}:FAIL:{stop.Id:N}");
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[DeliveryStop] gửi tin giao thất bại lỗi – bỏ qua");
            }
        }
    }
}

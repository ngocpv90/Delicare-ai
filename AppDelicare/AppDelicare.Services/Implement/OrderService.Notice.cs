using System.Globalization;
using System.Text;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KD-1.3 (D-165 d, o): phiếu báo suất ngày mai. Hệ thống soạn tin theo khách từ <c>Order/GetDay</c> (cùng nguồn số với Đơn hàng theo ngày) + món theo thực đơn
    /// của dòng đơn; KD sao chép (từng khách hoặc cả loạt) dán Zalo nhóm của khách rồi hệ thống ghi "Đã báo" (người, giờ, kênh).
    /// Không gửi tự động (Zalo cá nhân / nhóm không có API).
    /// </summary>
    public partial class OrderService
    {
        private static readonly string[] WeekdayNames = ["Chủ nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy"];
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        public async Task<IResult<OrderNoticeModel>> GetNotice(OrderNoticeRequest request)
        {
            try
            {
                var model = await BuildNoticeAsync(request);
                return Result<OrderNoticeModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetNotice: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<OrderNoticeSentModel>> MarkNoticeSent(OrderNoticeSentRequest request)
        {
            try
            {
                string channel = string.IsNullOrWhiteSpace(request.Channel) ? "ZALO" : request.Channel.Trim().ToUpperInvariant();
                if (!MenuChangeRequestService.CustomerSources.ContainsKey(channel))
                {
                    return Result<OrderNoticeSentModel>.Fail(ConstantHelper.Message.OrderNoticeChannelInvalid);
                }
                var ids = request.ListCustomerId.Distinct().ToList();
                if (ids.Count == 0)
                {
                    return Result<OrderNoticeSentModel>.Fail(ConstantHelper.Message.OrderNoticeNoCustomer);
                }
                var notice = await BuildNoticeAsync(new OrderNoticeRequest { MealDate = request.MealDate });
                var db = _unitOfWork.DbContext;
                DateTime now = _clock.Now;
                Guid by = ((ICurrentActor)_services.GetService(typeof(ICurrentActor))!).RequireActor().UserId;
                var result = new OrderNoticeSentModel { NoticeAt = now };
                foreach (Guid id in ids)
                {
                    var c = notice.ListCustomer.FirstOrDefault(x => x.CustomerId == id);
                    if (c == null || !c.HasNumber)
                    {
                        result.ListSkipped.Add(string.Format(ConstantHelper.Message.OrderNoticeSkipped, c?.CustomerName ?? id.ToString()));
                        continue;
                    }
                    foreach (Guid orderId in c.ListOrderId)
                    {
                        OrderNoticeLog.Record(db, orderId, channel, now, by);
                        result.OrderCount++;
                    }
                    result.CustomerCount++;
                }
                if (result.CustomerCount == 0)
                {
                    return new Result<OrderNoticeSentModel> { ResponseCode = 400, ResponseMessage = string.Join("; ", result.ListSkipped), Data = result };
                }
                await db.SaveChangesAsync();
                return Result<OrderNoticeSentModel>.Success(result, string.Format(ConstantHelper.Message.OrderNoticeSent, result.CustomerCount));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkNoticeSent: ", ex.ToString()));
                throw;
            }
        }

        private async Task<OrderNoticeModel> BuildNoticeAsync(OrderNoticeRequest request)
        {
            var db = _unitOfWork.DbContext;
            DateTime day = (request.MealDate ?? _clock.Today.AddDays(1)).Date;
            var dayModel = (await GetDay(new OrderDayRequest { MealDate = day, BranchId = request.BranchId })).Data ?? new OrderDayModel { MealDate = day };
            var customers = dayModel.ListCustomer.AsEnumerable();
            if (request.CustomerId is { } only)
            {
                customers = customers.Where(c => c.CustomerId == only);
            }
            if (request.Mine)
            {
                Guid? me = (_services.GetService(typeof(ICurrentActor)) as ICurrentActor)?.Actor?.UserId;
                customers = customers.Where(c => c.UserAssignId != null && c.UserAssignId == me);
            }
            var list = customers.ToList();
            var liveRows = list.SelectMany(c => c.ListRow).Where(r => r.OrderId != null && r.Status != OrderStatus.Cancelled && r.Total > 0).ToList();
            var orderIds = liveRows.Select(r => r.OrderId!.Value).ToList();
            var dishes = await NoticeDishesAsync(db, orderIds, day);
            var sent = await OrderNoticeLog.LatestAsync(db, orderIds, day.AddDays(-7));
            var names = await CommonAccess.UserNamesAsync(db, sent.Values.Select(s => s.By));
            var cutoff = CutoffOf(day);
            var model = new OrderNoticeModel { MealDate = day, CutoffAt = cutoff };
            foreach (var c in list)
            {
                var rows = c.ListRow.Where(r => r.OrderId != null && r.Status != OrderStatus.Cancelled && r.Total > 0).ToList();
                var item = new OrderNoticeCustomerModel
                {
                    CustomerId = c.CustomerId, CustomerCode = c.CustomerCode, CustomerName = c.CustomerName, UserAssignId = c.UserAssignId,
                    Total = rows.Sum(r => r.Total), HasNumber = rows.Count > 0, ListOrderId = [.. rows.Select(r => r.OrderId!.Value)],
                    Confirmed = rows.Count > 0 && rows.All(r => r.Status is not (OrderStatus.Draft or OrderStatus.Submitted)),
                };
                if (item.HasNumber)
                {
                    item.Text = NoticeText(c.CustomerName, day, cutoff, rows, dishes);
                    item.ListNoDish = [.. rows.SelectMany(r => r.ListMeal).Where(m => m.ListOption.Any(o => o.NoDish)).Select(m => m.MealType ?? string.Empty)
                        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(MenuService.MealRank).Select(MenuService.MealName)];
                    var last = item.ListOrderId.Where(sent.ContainsKey).Select(id => sent[id]).OrderByDescending(s => s.At).FirstOrDefault();
                    if (last.At != default)
                    {
                        item.NoticeAt = last.At;
                        item.NoticeChannel = last.Channel;
                        item.NoticeChannelName = MenuChangeRequestService.CustomerSources.GetValueOrDefault(last.Channel, last.Channel);
                        item.NoticeByName = last.By is { } by ? names.GetValueOrDefault(by) : null;
                    }
                }
                model.ListCustomer.Add(item);
            }
            model.CustomerCount = model.ListCustomer.Count;
            model.WithNumberCount = model.ListCustomer.Count(c => c.HasNumber);
            model.SentCount = model.ListCustomer.Count(c => c.NoticeAt != null);
            model.ConfirmedCount = model.ListCustomer.Count(c => c.Confirmed);
            return model;
        }

        /// <summary>
        /// Món theo (đơn, buổi, lựa chọn): thực đơn của dòng đơn × thứ của ngày ăn, <b>sau đổi món đã duyệt</b> (TDM-1, D-224 m – cùng hàm
        /// <see cref="ProductionRules.LinesAfterChanges"/> với kế hoạch sản xuất / nhu cầu mua); đổi một phần suất của đơn → thêm tên món mới cạnh món cũ.
        /// </summary>
        private static async Task<Dictionary<(Guid Order, string Meal, int Option), List<string>>> NoticeDishesAsync(DatabaseContext db, List<Guid> orderIds, DateTime day)
        {
            var result = new Dictionary<(Guid, string, int), List<string>>();
            if (orderIds.Count == 0)
            {
                return result;
            }
            int dow = MenuService.MenuDayOf(day);
            var lines = await db.OrderLine.AsNoTracking().Where(l => orderIds.Contains(l.OrderId) && !l.IsDeleted && l.MenuId != null && l.Quantity > 0).ToListAsync();
            var menuIds = lines.Select(l => l.MenuId!.Value).Distinct().ToList();
            var mls = await db.MenuLine.AsNoTracking().Where(m => menuIds.Contains(m.MenuId) && !m.IsDeleted && m.DayOfWeek == dow).ToListAsync();
            var changes = await ProductionRules.ApprovedMenuChangesAsync(db, day);
            var dishIds = mls.Select(m => m.DishId).Concat(changes.Select(c => c.RequestedDishId)).Distinct().ToList();
            var dishNames = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name ?? string.Empty);
            foreach (var l in lines)
            {
                string meal = (l.MealType ?? string.Empty).ToUpperInvariant();
                int option = l.MenuOptionNo ?? 1;
                var after = ProductionRules.LinesAfterChanges(mls, changes, l);
                var dishes = after.Where(m => m.MenuId == l.MenuId && string.Equals(m.MealType, l.MealType, StringComparison.OrdinalIgnoreCase) && (l.MenuOptionNo == null || (m.SequenceNo ?? 1) == option))
                    .OrderBy(m => m.SortOrder).Select(m => m.DishId).ToList();
                foreach (var c in changes.Where(c => !c.AllPortions && c.OrderId == l.OrderId && dishes.Contains(c.OriginalDishId)
                    && (c.MealType == null || (string.Equals(c.MealType, meal, StringComparison.OrdinalIgnoreCase) && (c.OptionNo ?? 1) == option))))
                {
                    dishes.Insert(dishes.IndexOf(c.OriginalDishId) + 1, c.RequestedDishId);
                }
                var names = dishes.Select(d => dishNames.GetValueOrDefault(d) ?? string.Empty).Where(n => n.Length > 0);
                var key = (l.OrderId, meal, option);
                if (!result.TryGetValue(key, out var list))
                {
                    result[key] = list = [];
                }
                list.AddRange(names.Where(n => !list.Contains(n)));
            }
            return result;
        }

        private static string MealName(string? mealType)
        {
            string s = MenuService.MealLabel(mealType).ToLower(Vi);
            return s.Length == 0 ? s : char.ToUpper(s[0], Vi) + s[1..];
        }

        /// <summary>Tin báo suất (mẫu mockup Việc của tôi – KD): ngày, khách, điểm giao × bữa × số suất, tổng, món từng bữa, dòng hạn điều chỉnh.</summary>
        internal string NoticeText(string? customerName, DateTime day, DateTime cutoff, List<OrderDayRowModel> rows,
            Dictionary<(Guid Order, string Meal, int Option), List<string>> dishes)
        {
            var sb = new StringBuilder($"DELI-CARE – Báo suất ăn {WeekdayNames[(int)day.DayOfWeek]} {day:dd/MM/yyyy}\nKhách: {customerName}\n");
            // Gộp các đơn cùng điểm giao (đơn tuần + đơn phát sinh) thành một dòng.
            foreach (var g in rows.GroupBy(r => r.DeliveryLocationId))
            {
                var meals = g.SelectMany(r => r.ListMeal).Where(m => m.Quantity > 0).GroupBy(m => m.MealType.ToUpperInvariant()).OrderBy(m => MenuService.MealRank(m.Key))
                    .Select(m => $"{MealName(m.Key)}: {m.Sum(x => x.Quantity).ToString("#,0.##", Vi)} suất");
                sb.Append($"\n• {g.First().LocationName ?? g.First().LocationCode} – ").Append(string.Join(" · ", meals));
            }
            sb.Append($"\nTổng: {rows.Sum(r => r.Total).ToString("#,0.##", Vi)} suất\n");
            // Món theo bữa (gộp các đơn của khách); bữa có nhiều lựa chọn thì ghi theo lựa chọn.
            var menu = rows.SelectMany(r => r.ListMeal.Where(m => m.Quantity > 0).SelectMany(m => m.ListOption.Where(o => o.Quantity > 0).DefaultIfEmpty(new OrderDayOptionModel { OptionNo = 1 })
                    .Select(o => (Meal: m.MealType.ToUpperInvariant(), Option: o.OptionNo, Dishes: dishes.GetValueOrDefault((r.OrderId!.Value, m.MealType.ToUpperInvariant(), o.OptionNo)) ?? []))))
                .GroupBy(x => (x.Meal, x.Option)).Select(g => (g.Key.Meal, g.Key.Option, Dishes: g.SelectMany(x => x.Dishes).Distinct().ToList()))
                .Where(x => x.Dishes.Count > 0).OrderBy(x => MenuService.MealRank(x.Meal)).ThenBy(x => x.Option).ToList();
            if (menu.Count > 0)
            {
                sb.Append('\n');
                foreach (var m in menu)
                {
                    bool many = menu.Count(x => x.Meal == m.Meal) > 1;
                    sb.Append($"Thực đơn {MealName(m.Meal).ToLower(Vi)}{(many ? $" (lựa chọn {m.Option})" : string.Empty)}: {string.Join(", ", m.Dishes)}\n");
                }
            }
            string until = cutoff.Date == _clock.Today ? $"trước {cutoff:HH:mm} hôm nay" : $"trước {cutoff:HH:mm} ngày {cutoff:dd/MM}";
            sb.Append($"\nAnh/chị cần điều chỉnh số suất vui lòng báo lại {until}. Cảm ơn anh/chị!");
            return sb.ToString();
        }
    }

    /// <summary>
    /// KD-1.3 (D-165 o, GAP-KD-01): "Đã báo khách" ghi vào sổ <c>IntegrationLog</c> (chỉ ghi thêm, sẵn có – không thêm bảng / cột): OperationCode PORTION_NOTICE_SENT,
    /// khóa PORTION_NOTICE:&lt;đơn&gt;:&lt;kênh&gt;:&lt;giờ&gt;, CreatedBy = người bấm. PROPOSED – BA/PO CONFIRM (chỗ lưu).
    /// </summary>
    public static class OrderNoticeLog
    {
        public const string Operation = "PORTION_NOTICE_SENT";
        private const string Prefix = "PORTION_NOTICE:";

        public static void Record(DatabaseContext db, Guid orderId, string channel, DateTime now, Guid by)
            => db.IntegrationLog.Add(new IntegrationLog
            {
                Id = Guid.NewGuid(), DirectionCode = "OUT", OperationCode = Operation, RequestAt = now, ResponseAt = now, LogStatus = "SENT",
                IdempotencyKey = $"{Prefix}{orderId:N}:{channel}:{now:yyyyMMddHHmmss}", CreatedBy = by, CreatedDate = now,
            });

        /// <summary>KD-1.5: mã đơn trong khóa PORTION_NOTICE:&lt;đơn N&gt;:… (null = khóa khác dạng).</summary>
        public static Guid? OrderIdOf(string? key)
            => key != null && key.StartsWith(Prefix) && key.Length >= Prefix.Length + 32 && Guid.TryParseExact(key.Substring(Prefix.Length, 32), "N", out Guid id) ? id : null;

        /// <summary>Lần báo gần nhất theo đơn (từ <paramref name="since"/>).</summary>
        public static async Task<Dictionary<Guid, (DateTime At, string Channel, Guid? By)>> LatestAsync(DatabaseContext db, IReadOnlyCollection<Guid> orderIds, DateTime since)
        {
            var map = new Dictionary<Guid, (DateTime At, string Channel, Guid? By)>();
            if (orderIds.Count == 0)
            {
                return map;
            }
            var rows = await db.IntegrationLog.AsNoTracking().Where(l => l.OperationCode == Operation && l.RequestAt >= since && l.IdempotencyKey != null && !l.IsDeleted)
                .Select(l => new { l.IdempotencyKey, l.RequestAt, l.CreatedBy }).ToListAsync();
            foreach (var r in rows)
            {
                string k = r.IdempotencyKey!;
                if (k.Length < Prefix.Length + 33 || !Guid.TryParseExact(k.Substring(Prefix.Length, 32), "N", out Guid id) || !orderIds.Contains(id))
                {
                    continue;
                }
                string channel = k[(Prefix.Length + 33)..].Split(':')[0];
                if (!map.TryGetValue(id, out var cur) || r.RequestAt > cur.At)
                {
                    map[id] = (r.RequestAt, channel, r.CreatedBy);
                }
            }
            return map;
        }
    }
}

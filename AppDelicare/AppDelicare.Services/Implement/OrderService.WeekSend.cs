using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.CustomerChannel;
using AppDelicare.Services.Implement.Knowledge;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// DKT-1.2 (D-169 d, e, l – anh chốt 2026-12-08): gửi khách MỘT tin cho cả tuần theo điểm giao + khách đồng ý / sửa số.
    /// <list type="bullet">
    /// <item><see cref="SendWeek"/>: ngày còn trống nhận số gợi ý (bản Forecast Đã công bố – chia lựa chọn như "Lấy số dự báo"), đơn Nháp → Đã gửi;
    ///   khách có người liên hệ đã liên kết Zalo → tin chờ gửi (bảng số + cách trả lời); không có → KD tải phiếu Excel điền sẵn. Ghi đã gửi (người, kênh, giờ).</item>
    /// <item><see cref="ReplyWeek"/> (bot khách): <b>ĐỒNG Ý</b> → các ngày chưa chốt của tuần đã gửi thành Đã xác nhận ngay (không qua "Lệnh của agent");
    ///   <b>SỬA T3 3000, T7 0</b> → lưu số khách (đơn vẫn Đã gửi – chờ KD xác nhận); ngày đã quá giờ chốt (20:00 hôm trước) → từ chối ngày đó.</item>
    /// </list>
    /// Không thêm bảng / cột: nhật ký gửi / trả lời ở <see cref="OrderWeekLog"/> (IntegrationLog – sổ chỉ ghi thêm). PROPOSED – BA/PO CONFIRM (chỗ lưu, GAP-KD-01).
    /// </summary>
    public partial class OrderService
    {
        /// <summary>Gửi bảng tuần cho khách (một hoặc nhiều điểm giao của 1 khách). Quyền Sửa đơn hàng.</summary>
        /// <summary>Ngày còn trống (chưa có đơn, chưa khóa) của điểm giao lấy số gợi ý (FillWeekFromForecast) → đơn Nháp. Dùng chung cho Gửi khách và Xác nhận thay khách (DKT-LATE). Trả lỗi (null = OK).</summary>
        private async Task<string?> FillEmptyDaysAsync(Guid customerId, Guid locationId, DateTime monday, List<string> warnings, Action<int> created)
        {
            var filled = await FillWeekFromForecast(new OrderWeekRequest { CustomerId = customerId, DeliveryLocationId = locationId, WeekStart = monday });
            if (filled.Data == null)
            {
                return filled.ResponseMessage;
            }
            var week = filled.Data;
            var emptyDays = week.ListDay.Where(d => d.OrderId == null && !d.Locked).Select(d => d.MealDate).ToHashSet();
            var cells = week.ListRow.SelectMany(r => r.ListCell.Where(c => emptyDays.Contains(c.MealDate.Date) && c.Quantity > 0)
                .Select(c => new OrderWeekCellRequest { MealDate = c.MealDate, ContractMealId = r.ContractMealId, ShiftId = r.ShiftId, MenuOptionNo = r.MenuOptionNo, Quantity = c.Quantity })).ToList();
            if (cells.Count > 0)
            {
                var saved = await SaveWeek(new OrderWeekSaveRequest { CustomerId = customerId, DeliveryLocationId = locationId, WeekStart = monday, ListCell = cells });
                created(saved.Data?.Created ?? 0);
                warnings.AddRange(saved.Data?.ListWarning ?? []);
            }
            return null;
        }

        public async Task<IResult<OrderWeekSendResultModel>> SendWeek(OrderWeekSendRequest request)
        {
            try
            {
                // KHT-4 (D-228 d): bật Kế hoạch tuần → gửi khách chỉ khi thực đơn tuần đã công bố (chặn ở máy chủ).
                if (await WeekPlanRules.CustomerMenuBlockAsync(_unitOfWork.DbContext, _rules, WeekOf(request.WeekStart), "gửi khách") is { } planBlock)
                {
                    return Result<OrderWeekSendResultModel>.Fail(planBlock);
                }
                var db = _unitOfWork.DbContext;
                DateTime monday = WeekOf(request.WeekStart), end = monday.AddDays(7), now = _clock.Now;
                if (IsPastOrderWeek(monday))
                {
                    return Result<OrderWeekSendResultModel>.Fail(ConstantHelper.Message.OrderWeekPast);
                }
                var (points, _) = await WeekPointsAsync(monday, null);
                var locIds = request.ListDeliveryLocationId ?? [];
                var mine = points.Where(p => p.CustomerId == request.CustomerId && (locIds.Count == 0 || locIds.Contains(p.LocationId))).ToList();
                if (mine.Count == 0)
                {
                    return Result<OrderWeekSendResultModel>.Fail(ConstantHelper.Message.OrderWeekSendNoPoint);
                }
                Guid by = ((ICurrentActor)_services.GetService(typeof(ICurrentActor))!).RequireActor().UserId;
                var zaloUsers = await ZaloContactsAsync(db, request.CustomerId);
                string channel = zaloUsers.Count > 0 ? OrderWeekLog.ChannelZalo
                    : string.IsNullOrWhiteSpace(request.Channel) ? OrderWeekLog.ChannelExcel : request.Channel.Trim().ToUpperInvariant();
                var result = new OrderWeekSendResultModel { WeekStart = monday, Channel = channel };
                var text = new StringBuilder();
                foreach (var p in mine)
                {
                    string? fillError = await FillEmptyDaysAsync(p.CustomerId, p.LocationId, monday, result.ListWarning, n => result.Created += n);
                    if (fillError != null)
                    {
                        result.ListError.Add($"{p.LocationName}: {fillError}");
                        continue;
                    }
                    var drafts = await db.Order.AsNoTracking()
                        .Where(o => !o.IsDeleted && o.DeliveryLocationId == p.LocationId && o.MealDate >= monday && o.MealDate < end && o.Status == OrderStatus.Draft)
                        .Select(o => new { o.Id, o.MealDate, No = o.OrderNumber ?? o.OrderNo }).ToListAsync();
                    foreach (var d in drafts.Where(d => !IsAfterCutoff(d.MealDate)))
                    {
                        var s = await Submit(new OrderActionRequest { Id = d.Id });
                        if (s.ResponseCode == (int)HttpStatusCode.OK)
                        {
                            result.Submitted++;
                        }
                        else
                        {
                            result.ListError.Add($"{d.No} ({Day(d.MealDate)}): {s.ResponseMessage}");
                        }
                    }
                    var (line, split) = await WeekLineAsync(db, p.LocationId, monday);
                    if (line.Count(q => q != null) == 0)
                    {
                        result.ListError.Add(string.Format(ConstantHelper.Message.OrderWeekSendEmpty, p.LocationName));
                        continue;
                    }
                    OrderWeekLog.Record(db, p.LocationId, monday, OrderWeekLog.Sent, channel, now, by);
                    result.Points++;
                    result.ListPoint.Add(p.LocationName ?? p.LocationCode ?? string.Empty);
                    text.Append("📍 ").Append(p.LocationName).Append(": ").AppendLine(WeekText(monday, line));
                    foreach (string t in split)
                    {
                        text.Append("   ").AppendLine(t);
                    }
                    // YCD-5 (D-230 r): báo khách định lượng riêng TGĐ đã duyệt (yêu cầu chờ duyệt không báo – chưa chắc có).
                    if (_rules.DishPortion.Enabled && await SpecialPortionTextAsync(db, p.LocationId, monday) is { } own)
                    {
                        text.Append("   ").AppendLine(own);
                    }
                }
                if (result.Points == 0)
                {
                    return new Result<OrderWeekSendResultModel> { ResponseCode = 400, ResponseMessage = string.Join("; ", result.ListError.DefaultIfEmpty(ConstantHelper.Message.OrderWeekSendNoPoint)), Data = result };
                }
                if (channel == OrderWeekLog.ChannelZalo)
                {
                    string customerName = mine[0].CustomerName ?? string.Empty;
                    string body = $"DELI-CARE gửi {customerName} số suất dự kiến tuần {monday:dd/MM} – {monday.AddDays(6):dd/MM}:\n{text}"
                        + $"Trả lời ĐỒNG Ý để xác nhận cả tuần, hoặc SỬA + ngày + số (vd SỬA T3 3000, T7 0). Xem thực đơn: nhắn 2.\n"
                        + (IsWeekLocked(monday)
                            ? "Hạn trả lời: 20:00 hôm trước mỗi ngày ăn (đã qua mốc chốt tuần – KD xác nhận khi khách trả lời)."
                            : $"Hạn trả lời: 20:00 {WeekLockOf(monday)?.ToString("dd/MM", CultureInfo.InvariantCulture) ?? "thứ Sáu"} – sau đó hệ thống xác nhận theo số trên.");
                    foreach (Guid u in zaloUsers)
                    {
                        if (await CustomerNotifier.EnqueueAsync(db, u, body, $"ORDER_WEEK_SEND:{request.CustomerId:N}:{monday:yyyyMMdd}:{u:N}:{now:yyyyMMddHHmm}", now, by))
                        {
                            result.ZaloMessages++;
                        }
                    }
                }
                await db.SaveChangesAsync();
                string msg = string.Format(channel == OrderWeekLog.ChannelZalo ? ConstantHelper.Message.OrderWeekSentZalo : ConstantHelper.Message.OrderWeekSentManual, result.Points, Day(monday));
                return Result<OrderWeekSendResultModel>.Success(result, msg);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SendWeek: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// Tổng suất theo ngày của điểm giao trong tuần (null = không có đơn) – đúng số đang hiện ở bước 2: đơn tuần sớm nhất mỗi ngày, không gộp đơn phát sinh.
        /// D-232 (i): bữa Sáng, Đêm khách không ăn trọn Lựa chọn 1 → thêm dòng "Sáng T2, T4: Lựa chọn 1 170, Lựa chọn 2 80".
        /// </summary>
        private static async Task<(decimal?[] Line, List<string> Split)> WeekLineAsync(DatabaseContext db, Guid locationId, DateTime monday)
        {
            DateTime end = monday.AddDays(7);
            var rows = await db.Order.AsNoTracking()
                .Where(o => !o.IsDeleted && o.DeliveryLocationId == locationId && o.MealDate >= monday && o.MealDate < end && o.Status != OrderStatus.Cancelled && o.ExtraReasonCode == null)
                .OrderBy(o => o.CreatedDate).Select(o => new { o.Id, o.MealDate, Q = o.TotalQuantity ?? 0m }).ToListAsync();
            rows = rows.GroupBy(r => r.MealDate.Date).Select(g => g.First()).ToList();
            var line = new decimal?[7];
            foreach (var r in rows)
            {
                int i = (int)(r.MealDate.Date - monday).TotalDays;
                line[i] = (line[i] ?? 0m) + r.Q;
            }
            var ids = rows.Select(r => r.Id).ToList();
            var parts = (await db.OrderLine.AsNoTracking().Where(l => ids.Contains(l.OrderId) && !l.IsDeleted && l.Quantity > 0 && (l.MealType == "SANG" || l.MealType == "DEM"))
                    .Select(l => new { l.OrderId, l.MealType, l.MenuOptionNo, l.Quantity }).ToListAsync())
                .GroupBy(l => (l.OrderId, l.MealType)).Select(g => (Day: (int)(rows.First(r => r.Id == g.Key.OrderId).MealDate.Date - monday).TotalDays, Meal: g.Key.MealType!,
                    Options: g.GroupBy(l => MenuOptionRules.OptionOf(l.MenuOptionNo)).OrderBy(x => x.Key).Select(x => (No: x.Key, Qty: x.Sum(l => l.Quantity))).ToList()))
                .Where(x => x.Options.Any(o => o.No != 1))
                .Select(x => (x.Day, x.Meal, Text: string.Join(", ", x.Options.Select(o => $"{MenuService.OptionName(x.Meal, o.No)} {ProductionRules.NumVi(o.Qty)}")))).ToList();
            var split = parts.GroupBy(x => (x.Meal, x.Text)).OrderBy(g => MenuService.MealRank(g.Key.Meal)).ThenBy(g => g.Min(x => x.Day))
                .Select(g => $"{MenuService.MealName(g.Key.Meal)} {string.Join(", ", g.Select(x => x.Day).Order().Select(d => DayCodes[d]))}: {g.Key.Text}").ToList();
            return (line, split);
        }

        private static readonly string[] DayCodes = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"];

        /// <summary>YCD-5: "Định lượng riêng: Cá kho 350 g (T3, T4) · …" – yêu cầu đổi định lượng TGĐ đã duyệt của điểm giao trong tuần; không có → null.</summary>
        public static async Task<string?> SpecialPortionTextAsync(DatabaseContext db, Guid locationId, DateTime monday)
        {
            var rows = await db.MealSpecialRequest.AsNoTracking()
                .Where(r => !r.IsDeleted && r.DeliveryLocationId == locationId && r.WeekStart == monday && r.RequestType == MealSpecialRequestType.Portion
                    && r.Status == MealSpecialRequestStatus.Approved && r.DishId != null && r.RequestedSize != null)
                .Select(r => new { r.MealDate, r.DishId, r.RequestedSize, r.UnitId }).ToListAsync();
            if (rows.Count == 0)
            {
                return null;
            }
            var dishIds = rows.Select(r => r.DishId!.Value).Distinct().ToList();
            var names = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            var units = await DishPortionRules.LoadUnitsAsync(db);
            var unitIds = rows.Where(r => r.UnitId != null).Select(r => r.UnitId!.Value).Distinct().ToList();
            var unitNames = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            var parts = rows.GroupBy(r => (Dish: r.DishId!.Value, Size: r.RequestedSize!.Value, r.UnitId))
                .Select(g => $"{names.GetValueOrDefault(g.Key.Dish)} {DishPortionRules.Text(g.Key.Size, units.IsCount(g.Key.UnitId) && g.Key.UnitId is { } u ? unitNames.GetValueOrDefault(u) ?? "cái" : "g")}"
                    + $" ({string.Join(", ", g.Select(r => (int)(r.MealDate.Date - monday).TotalDays).Distinct().OrderBy(i => i).Where(i => i is >= 0 and < 7).Select(i => DayCodes[i]))})");
            return "Định lượng riêng: " + string.Join(" · ", parts);
        }

        private static string WeekText(DateTime monday, decimal?[] line)
            => string.Join(" · ", Enumerable.Range(0, 7).Where(i => line[i] != null).Select(i => $"{DayCodes[i]} {DeliveryRules.Num(line[i]!.Value)}"));

        /// <summary>Người liên hệ của khách đã liên kết Zalo (tài khoản CUSTOMER còn hoạt động).</summary>
        private static Task<List<Guid>> ZaloContactsAsync(DatabaseContext db, Guid customerId)
            => (from cc in db.CustomerContact.AsNoTracking()
                join u in db.User.AsNoTracking() on cc.UserId equals u.Id
                join x in db.UserExternalIdentity.AsNoTracking() on u.Id equals x.UserId
                join ch in db.IntegrationChannel.AsNoTracking() on x.IntegrationChannelId equals ch.Id
                where cc.CustomerId == customerId && !cc.IsDeleted && !u.IsDeleted && u.IsActive && !x.IsDeleted && x.IdentityStatus == MessagingCode.Identity.Active
                      && ch.ProviderCode == MessagingCode.ProviderZalo && !ch.IsDeleted
                select u.Id).Distinct().ToListAsync();

        [GeneratedRegex(@"(T\s*[2-8]|CN|C\s*N)\s*[:=]?\s*(\d+)", RegexOptions.IgnoreCase)]
        private static partial Regex DayQtyRx();

        /// <summary>
        /// Bot khách: "ĐỒNG Ý" / "SỬA [mã điểm] T3 3000, T7 0" cho tuần đã gửi gần nhất (chưa chốt tuần). Trả câu trả lời cho khách; null = không phải lệnh tuần
        /// (hoặc khách chưa được gửi tuần nào) – kênh xử lý tiếp như cũ. Người thao tác = tài khoản khách (đã liên kết Zalo).
        /// </summary>
        public async Task<string?> ReplyWeek(Guid customerId, Guid customerUserId, string text)
        {
            string folded = KnowledgeVault.Fold(text).Trim();
            bool agree = folded.StartsWith("dong y", StringComparison.Ordinal) || folded is "ok" or "dy";
            bool edit = folded.StartsWith("sua ", StringComparison.Ordinal) || folded.StartsWith("sua:", StringComparison.Ordinal);
            if (!agree && !edit)
            {
                return null;
            }
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime now = _clock.Now;
                var locs = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => l.CustomerId == customerId && !l.IsDeleted)
                    .Select(l => new { l.Id, l.Code, l.Name }).ToListAsync();
                var sent = await OrderWeekLog.StateAsync(db, locs.Select(l => l.Id).ToList(), now.Date.AddDays(-7), [OrderWeekLog.Sent]);
                var open = sent.Where(s => WeekLockOf(s.Value.Monday) is not { } wl || now < wl.AddDays(7)).ToList();
                if (open.Count == 0)
                {
                    return null;
                }
                DateTime monday = open.Max(s => s.Value.Monday);
                var targets = open.Where(s => s.Value.Monday == monday).Select(s => s.Key).ToList();
                using var actor = ((ICurrentActor)_services.GetService(typeof(ICurrentActor))!).BeginScope(ActorInfo.ForUser(customerUserId));
                if (agree)
                {
                    int confirmed = 0, late = 0;
                    foreach (Guid loc in targets)
                    {
                        var orders = await db.Order.AsNoTracking()
                            .Where(o => !o.IsDeleted && o.DeliveryLocationId == loc && o.MealDate >= monday && o.MealDate < monday.AddDays(7) && (o.Status == OrderStatus.Submitted || o.Status == OrderStatus.Draft))
                            .Select(o => new { o.Id, o.MealDate, o.Status }).ToListAsync();
                        foreach (var o in orders)
                        {
                            if (IsAfterCutoff(o.MealDate))
                            {
                                late++;
                                continue;
                            }
                            if (o.Status == OrderStatus.Draft && (await Submit(new OrderActionRequest { Id = o.Id })).ResponseCode != (int)HttpStatusCode.OK)
                            {
                                continue;
                            }
                            if ((await Confirm(new OrderActionRequest { Id = o.Id })).ResponseCode == (int)HttpStatusCode.OK)
                            {
                                confirmed++;
                            }
                        }
                        OrderWeekLog.Record(db, loc, monday, OrderWeekLog.Agree, OrderWeekLog.ChannelZalo, now, customerUserId);
                    }
                    await db.SaveChangesAsync();
                    return string.Format(ConstantHelper.Message.OrderWeekReplyAgreed, Day(monday), confirmed) + (late > 0 ? " " + string.Format(ConstantHelper.Message.OrderWeekReplyLate, late) : string.Empty);
                }
                // SỬA: nhiều điểm → bắt ghi mã điểm (token sau "sua").
                var tok = text.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries);
                Guid target;
                if (targets.Count == 1)
                {
                    target = targets[0];
                }
                else
                {
                    var hit = tok.Skip(1).Select(t => locs.FirstOrDefault(l => targets.Contains(l.Id) && string.Equals(l.Code, t, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(l => l != null);
                    if (hit == null)
                    {
                        return string.Format(ConstantHelper.Message.OrderWeekReplyPickPoint, string.Join(", ", locs.Where(l => targets.Contains(l.Id)).Select(l => $"{l.Code} ({l.Name})")));
                    }
                    target = hit.Id;
                }
                var edits = DayQtyRx().Matches(text).Select(m =>
                {
                    string d = Regex.Replace(m.Groups[1].Value.ToUpperInvariant(), @"\s", string.Empty);
                    int idx = d == "CN" || d == "T8" ? 6 : d[1] - '2';
                    return (Index: idx, Qty: decimal.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
                }).GroupBy(e => e.Index).Select(g => g.Last()).ToList();
                if (edits.Count == 0)
                {
                    return ConstantHelper.Message.OrderWeekReplyEditHelp;
                }
                var (week, error) = await BuildWeekAsync(customerId, target, monday);
                if (error != null)
                {
                    return error;
                }
                // DKT-3.1b (D-211 m): điểm 1 bữa → ghi như cũ; ngày có nhiều bữa → không tự chia: ghi "Khách sửa số" (EDIT – thẻ việc KD) + nội dung tin, KD nhập theo bữa.
                var (cells, done, refused, multi) = DayTotalsOneMeal(week!, monday, edits);
                if (multi.Count > 0 && cells.Count == 0)
                {
                    OrderWeekLog.Record(db, target, monday, OrderWeekLog.Edit, OrderWeekLog.ChannelZalo, now, customerUserId, text);
                    await db.SaveChangesAsync();
                }
                if (cells.Count > 0)
                {
                    var saved = await SaveWeek(new OrderWeekSaveRequest { CustomerId = customerId, DeliveryLocationId = target, WeekStart = monday, ListCell = cells, Note = "Khách sửa số qua Zalo" });
                    if (saved.ResponseCode != (int)HttpStatusCode.OK)
                    {
                        return saved.ResponseMessage;
                    }
                    var newDrafts = await db.Order.AsNoTracking()
                        .Where(o => !o.IsDeleted && o.DeliveryLocationId == target && o.MealDate >= monday && o.MealDate < monday.AddDays(7) && o.Status == OrderStatus.Draft)
                        .Select(o => new { o.Id, o.MealDate }).ToListAsync();
                    foreach (var d in newDrafts.Where(d => !IsAfterCutoff(d.MealDate)))
                    {
                        await Submit(new OrderActionRequest { Id = d.Id });
                    }
                    OrderWeekLog.Record(db, target, monday, OrderWeekLog.Edit, OrderWeekLog.ChannelZalo, now, customerUserId, multi.Count > 0 ? text : null);
                    await db.SaveChangesAsync();
                }
                var refusedOrders = await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && o.DeliveryLocationId == target && o.MealDate >= monday && o.MealDate < monday.AddDays(7) && o.Status != OrderStatus.Cancelled)
                    .Select(o => new { o.Id, o.MealDate }).ToListAsync();
                foreach (var o in refusedOrders.Where(o => refused.Contains(DayCodes[(int)(o.MealDate.Date - monday).TotalDays])))
                {
                    BotRefusalLog.Record(db, o.Id, now, ConstantHelper.Message.OrderWeekReplyRefused);
                }
                if (refused.Count > 0)
                {
                    await db.SaveChangesAsync();
                }
                return (done.Count > 0 ? string.Format(ConstantHelper.Message.OrderWeekReplyEdited, string.Join(", ", done)) : string.Empty)
                    + (multi.Count > 0 ? (done.Count > 0 ? "\n" : string.Empty) + string.Format(ConstantHelper.Message.OrderWeekReplyMultiMeal, string.Join(", ", multi)) : string.Empty)
                    + (refused.Count > 0 ? (done.Count > 0 ? "\n" : string.Empty) + string.Format(ConstantHelper.Message.OrderWeekReplyRefused, string.Join(", ", refused)) : string.Empty);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ReplyWeek: ", ex.ToString()));
                throw;
            }
        }
    }

    public partial class OrderService
    {
        /// <summary>
        /// DKT-3.1b (D-211 l, m): số cả bữa của (ngày, suất hợp đồng) → dòng của chính bữa đó; KHÔNG chia sang bữa khác. null = bữa không có dòng sửa được ngày đó.
        /// MKT-1 (D-227 c): chia trong bữa bằng <see cref="MealSplitRules.Distribute"/> – đã đổi toàn bộ (mặc định 0) → suất thêm đi theo menu đã đổi;
        /// đổi một phần → suất thêm vào mặc định; giảm theo tỉ lệ như cũ.
        /// </summary>
        private static List<OrderWeekCellRequest>? MealTotalToCells(OrderWeekModel week, int index, Guid contractMealId, decimal qty)
        {
            var rows = week.ListRow.Where(r => r.ContractMealId == contractMealId && r.ListCell[index].Available && !r.ListCell[index].Locked).ToList();
            if (rows.Count == 0)
            {
                return null;
            }
            var g = rows.GroupBy(r => r.ShiftId).OrderByDescending(x => x.Any(r => r.IsDefault)).First().OrderByDescending(r => r.IsDefault).ThenByDescending(r => r.ListCell[index].Quantity).ToList();
            DateTime day = week.WeekStart.AddDays(index);
            var extras = g.Where(r => !r.IsDefault).ToList();
            var def = g.FirstOrDefault(r => r.IsDefault);
            var split = MealSplitRules.Distribute(def?.ListCell[index].Quantity ?? 0m, extras.Select(r => r.ListCell[index].Quantity).ToList(), qty, def != null);
            var eq = split.Extras;
            decimal defQty = split.Default;
            var cells = new List<OrderWeekCellRequest>();
            if (def != null)
            {
                cells.Add(new OrderWeekCellRequest { MealDate = day, ContractMealId = def.ContractMealId, ShiftId = def.ShiftId, MenuOptionNo = def.MenuOptionNo, Quantity = defQty });
            }
            for (int e = 0; e < extras.Count; e++)
            {
                cells.Add(new OrderWeekCellRequest { MealDate = day, ContractMealId = extras[e].ContractMealId, ShiftId = extras[e].ShiftId, MenuOptionNo = extras[e].MenuOptionNo, Quantity = eq[e] });
            }
            return cells;
        }

        /// <summary>Các bữa (suất hợp đồng) còn sửa được của ngày <paramref name="index"/>.</summary>
        private static List<Guid> EditableMeals(OrderWeekModel week, int index)
            => week.ListRow.Where(r => r.ListCell[index].Available && !r.ListCell[index].Locked).Select(r => r.ContractMealId).Distinct().ToList();

        /// <summary>
        /// Số TỔNG của ngày (khách nhắn / ngăn Nhập số): chỉ ghi khi ngày có đúng 1 bữa; nhiều bữa → không chia (MultiMeal), ngày quá giờ chốt / khóa / không có bữa → Refused.
        /// </summary>
        private (List<OrderWeekCellRequest> Cells, List<string> Done, List<string> Refused, List<string> MultiMeal) DayTotalsOneMeal(OrderWeekModel week, DateTime monday, IEnumerable<(int Index, decimal Qty)> edits)
        {
            var cells = new List<OrderWeekCellRequest>();
            List<string> done = [], refused = [], multi = [];
            foreach (var (index, qty) in edits)
            {
                DateTime day = monday.AddDays(index);
                var dayModel = week.ListDay.First(d => d.MealDate == day);
                var meals = EditableMeals(week, index);
                if (IsAfterCutoff(day) || dayModel.Locked || meals.Count == 0)
                {
                    refused.Add(DayCodes[index]);
                    continue;
                }
                if (meals.Count > 1)
                {
                    multi.Add($"{DayCodes[index]} {DeliveryRules.Num(qty)}");
                    continue;
                }
                cells.AddRange(MealTotalToCells(week, index, meals[0], qty)!);
                done.Add($"{DayCodes[index]} {DeliveryRules.Num(qty)}");
            }
            return (cells, done, refused, multi);
        }

        /// <summary>
        /// DKT-1.4 (D-169 g): sửa tại ô của bảng Tổng quan tuần – số tổng của (điểm giao, ngày) → chia dòng như khách báo, lưu như SaveWeek
        /// (đơn Đã xác nhận lệch &gt; ngưỡng → gửi duyệt như cũ; ngày quá giờ chốt → báo lại). Quyền Sửa đơn hàng.
        /// </summary>
        public async Task<IResult<OrderWeekSaveModel>> SaveWeekTotals(OrderWeekTotalsRequest request)
        {
            try
            {
                // KHT-5 (D-228): kế hoạch tuần đang chờ duyệt → khóa lệnh sửa của Kinh doanh (khách trả lời vẫn ghi).
                if (await WeekPlanRules.SalesEditBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(request.WeekStart)) is { } planLock)
                {
                    return Result<OrderWeekSaveModel>.Fail(planLock);
                }
                DateTime monday = MondayOf(request.WeekStart);
                if (IsPastOrderWeek(monday))
                {
                    return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderWeekPast);
                }
                var edits = (request.ListDay ?? []).Where(d => d.MealDate.Date >= monday && d.MealDate.Date < monday.AddDays(7))
                    .Select(d => (Index: (int)(d.MealDate.Date - monday).TotalDays, Qty: d.Quantity)).ToList();
                if (edits.Count == 0 || edits.Any(e => e.Qty < 0))
                {
                    return Result<OrderWeekSaveModel>.Fail(ConstantHelper.Message.OrderQuantityNegative);
                }
                var (week, error) = await BuildWeekAsync(request.CustomerId, request.DeliveryLocationId, monday);
                if (error != null)
                {
                    return Result<OrderWeekSaveModel>.Fail(error);
                }
                var (cells, _, refused, multi) = DayTotalsOneMeal(week!, monday, edits);
                if (cells.Count == 0)
                {
                    return Result<OrderWeekSaveModel>.Fail(multi.Count > 0
                        ? string.Format(ConstantHelper.Message.OrderWeekTotalsMultiMeal, string.Join(", ", multi))
                        : string.Format(ConstantHelper.Message.OrderWeekTotalsLocked, string.Join(", ", refused)));
                }
                var saved = await SaveWeek(new OrderWeekSaveRequest { CustomerId = request.CustomerId, DeliveryLocationId = request.DeliveryLocationId, WeekStart = monday, ListCell = cells });
                if (saved.Data != null && refused.Count > 0)
                {
                    saved.Data.ListWarning.Add(string.Format(ConstantHelper.Message.OrderWeekTotalsLocked, string.Join(", ", refused)));
                }
                if (saved.Data != null && multi.Count > 0)
                {
                    saved.Data.ListWarning.Add(string.Format(ConstantHelper.Message.OrderWeekTotalsMultiMeal, string.Join(", ", multi)));
                }
                return saved;
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveWeekTotals: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// DKT-1.4 (D-169 g, h): trạng thái xác nhận từng dòng (điểm giao) của bảng Tổng quan tuần + tiến độ 4 bước.
        /// CONFIRMED (Khách đồng ý / KD xác nhận / Hệ thống tự xác nhận – ai, kênh, giờ) · EDIT (khách sửa số) · WAIT (chờ khách – gửi lúc, kênh) ·
        /// UNSENT (có số gợi ý / số nhập, chưa gửi) · NEW (khách mới – chưa có số gợi ý, chưa nhập) · NONE (không có ngày trong hợp đồng).
        /// </summary>
        private async Task AttachConfirmStateAsync(OrderWeekOverviewModel model)
        {
            var db = _unitOfWork.DbContext;
            DateTime monday = model.WeekStart;
            var pts = model.ListCustomer.SelectMany(c => c.ListPoint).ToList();
            var log = await OrderWeekLog.StateAsync(db, pts.Select(p => p.DeliveryLocationId).ToList(), monday, null, monday);
            var sent = await OrderWeekLog.StateAsync(db, pts.Select(p => p.DeliveryLocationId).ToList(), monday, [OrderWeekLog.Sent], monday);
            var users = await CommonAccess.UserNamesAsync(db, log.Values.Select(v => v.By).Concat(sent.Values.Select(v => v.By)));
            var contactIds = log.Values.Where(v => v.Kind is OrderWeekLog.Agree or OrderWeekLog.Edit && v.By != null).Select(v => v.By!.Value).Distinct().ToList();
            var contacts = await db.CustomerContact.AsNoTracking().Where(c => c.UserId != null && contactIds.Contains(c.UserId.Value) && !c.IsDeleted)
                .Select(c => new { UserId = c.UserId!.Value, Name = c.FullName ?? c.Name }).ToListAsync();
            string Who(Guid? id) => id is { } g ? contacts.FirstOrDefault(c => c.UserId == g)?.Name ?? users.GetValueOrDefault(g) ?? string.Empty : string.Empty;
            model.SuggestFrom = monday.AddDays(-7);
            foreach (var p in pts)
            {
                var cells = p.ListCell.Where(c => c.Status != CellNoContract).ToList();
                var withOrder = cells.Where(c => c.Status != CellNone).ToList();
                p.HasSuggestion = cells.Any(c => c.Forecast is > 0);
                if (sent.TryGetValue(p.DeliveryLocationId, out var s))
                {
                    p.SentAt = s.At;
                    p.SentChannel = s.Channel;
                }
                log.TryGetValue(p.DeliveryLocationId, out var last);
                bool allConfirmed = withOrder.Count > 0 && withOrder.All(c => c.Status is CellConfirmed or CellLocked);
                if (cells.Count == 0)
                {
                    p.ConfirmState = "NONE";
                }
                else if (allConfirmed)
                {
                    p.ConfirmState = "CONFIRMED";
                    (p.ConfirmText, p.ConfirmBy, p.ConfirmChannel, p.ConfirmAt) = last?.Kind switch
                    {
                        OrderWeekLog.Agree => ("Khách đồng ý", Who(last.By), last.Channel, (DateTime?)last.At),
                        OrderWeekLog.Auto => ("Hệ thống tự xác nhận", string.Empty, last.Channel, last.At),
                        OrderWeekLog.Kd => ("KD xác nhận", Who(last.By), last.Channel, last.At),
                        _ => ("Đã xác nhận", string.Empty, null, null),
                    };
                    model.ConfirmedPoints++;
                }
                else if (last?.Kind == OrderWeekLog.Edit)
                {
                    (p.ConfirmState, p.ConfirmText, p.ConfirmBy, p.ConfirmChannel, p.ConfirmAt) = ("EDIT", "Khách sửa số", Who(last.By), last.Channel, last.At);
                    model.EditPoints++;
                }
                else if (last?.Kind is OrderWeekLog.Sent or OrderWeekLog.Agree or OrderWeekLog.Kd or OrderWeekLog.Auto && p.SentAt != null)
                {
                    (p.ConfirmState, p.ConfirmText, p.ConfirmBy, p.ConfirmChannel, p.ConfirmAt) = ("WAIT", "Chờ khách", Who(s?.By), p.SentChannel, p.SentAt);
                    model.WaitPoints++;
                }
                else if (!p.HasSuggestion && withOrder.Count == 0)
                {
                    (p.ConfirmState, p.ConfirmText) = ("NEW", "Chưa có số");
                    model.NewPoints++;
                }
                else
                {
                    (p.ConfirmState, p.ConfirmText) = ("UNSENT", "Chưa gửi");
                    model.UnsentPoints++;
                }
                if (p.SentAt != null || p.ConfirmState == "CONFIRMED")
                {
                    model.SentPoints++;
                }
            }
        }
    }

    public partial class OrderService
    {
        /// <summary>
        /// DKT-1.3 (D-169 f): job chốt tuần (Thứ 6 20:00) – điểm giao đã gửi khách tuần <paramref name="monday"/> mà khách chưa trả lời (mục mới nhất = SENT)
        /// → xác nhận các đơn Đã gửi / Nháp còn trước giờ chốt theo số đã gửi, ghi "Hệ thống tự xác nhận" (AUTO; AuditChange của đơn ghi job).
        /// Chưa gửi / khách mới / khách sửa số chờ KD → không tự xác nhận. Trả danh sách theo KD phụ trách để báo.
        /// </summary>
        public async Task<OrderWeekAutoConfirmModel> AutoConfirmWeek(DateTime monday)
        {
            var db = _unitOfWork.DbContext;
            monday = MondayOf(monday);
            DateTime end = monday.AddDays(7), now = _clock.Now;
            Guid by = ((ICurrentActor)_services.GetService(typeof(ICurrentActor))!).RequireActor().UserId;
            var (points, _) = await WeekPointsAsync(monday, null);
            var state = await OrderWeekLog.StateAsync(db, points.Select(p => p.LocationId).ToList(), monday, null, monday);
            var result = new OrderWeekAutoConfirmModel { WeekStart = monday };
            var owners = await db.Customer.AsNoTracking().Where(c => points.Select(p => p.CustomerId).Contains(c.Id)).Select(c => new { c.Id, c.UserAssignId }).ToDictionaryAsync(c => c.Id, c => c.UserAssignId);
            foreach (var p in points.Where(p => state.TryGetValue(p.LocationId, out var s) && s.Kind == OrderWeekLog.Sent))
            {
                var orders = await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && o.DeliveryLocationId == p.LocationId && o.MealDate >= monday && o.MealDate < end && (o.Status == OrderStatus.Submitted || o.Status == OrderStatus.Draft))
                    .Select(o => new { o.Id, o.MealDate, o.Status }).ToListAsync();
                int n = 0;
                foreach (var o in orders.Where(o => !IsAfterCutoff(o.MealDate)))
                {
                    if (o.Status == OrderStatus.Draft && (await Submit(new OrderActionRequest { Id = o.Id })).ResponseCode != (int)HttpStatusCode.OK)
                    {
                        continue;
                    }
                    if ((await Confirm(new OrderActionRequest { Id = o.Id })).ResponseCode == (int)HttpStatusCode.OK)
                    {
                        n++;
                    }
                }
                OrderWeekLog.Record(db, p.LocationId, monday, OrderWeekLog.Auto, OrderWeekLog.ChannelSystem, now, by);
                result.Points++;
                result.Orders += n;
                string label = $"{p.CustomerName} · {p.LocationName}";
                Guid owner = owners.GetValueOrDefault(p.CustomerId) ?? Guid.Empty;
                if (!result.ByOwner.TryGetValue(owner, out var list))
                {
                    result.ByOwner[owner] = list = [];
                }
                list.Add(label);
            }
            if (result.Points > 0)
            {
                await db.SaveChangesAsync();
            }
            return result;
        }
    }

    /// <summary>
    /// DKT-1.2 / 1.3: nhật ký gửi / trả lời tuần theo điểm giao – IntegrationLog OperationCode ORDER_WEEK, khóa
    /// ORDER_WEEK:&lt;điểm N&gt;:&lt;thứ Hai yyyyMMdd&gt;:&lt;loại&gt;:&lt;kênh&gt;:&lt;giờ&gt;; CreatedBy = người gửi / tài khoản khách / job. Sổ chỉ ghi thêm (không bảng / cột mới).
    /// Loại: SENT (đã gửi khách) · AGREE (khách đồng ý) · EDIT (khách sửa số) · KD (KD xác nhận thay khách – kênh khách báo) · AUTO (hệ thống tự xác nhận 20:00 Thứ 6).
    /// </summary>
    public static class OrderWeekLog
    {
        public const string Operation = "ORDER_WEEK";
        public const string Sent = "SENT", Agree = "AGREE", Edit = "EDIT", Auto = "AUTO", Kd = "KD";
        public const string ChannelZalo = "ZALO", ChannelExcel = "EXCEL", ChannelSystem = "SYSTEM";
        private const string Prefix = "ORDER_WEEK:";

        /// <param name="note">DKT-3.1b: nội dung tin khách (lịch sử) khi không ghi được số – lưu cột ErrorMessage có sẵn.</param>
        public static void Record(DatabaseContext db, Guid locationId, DateTime monday, string kind, string channel, DateTime now, Guid by, string? note = null)
            => db.IntegrationLog.Add(new IntegrationLog
            {
                ErrorMessage = note == null ? null : note.Length > 500 ? note[..500] : note,
                Id = Guid.NewGuid(), DirectionCode = kind == Sent ? "OUT" : "IN", OperationCode = Operation, RequestAt = now, ResponseAt = now, LogStatus = kind,
                IdempotencyKey = $"{Prefix}{locationId:N}:{monday:yyyyMMdd}:{kind}:{channel}:{now:yyyyMMddHHmmssfff}", CreatedBy = by, CreatedDate = now,
            });

        public sealed record Entry(DateTime Monday, string Kind, string Channel, DateTime At, Guid? By);

        private static int Rank(string kind) => kind switch { Sent => 0, Edit => 1, Agree => 2, Kd => 2, Auto => 3, _ => -1 };

        /// <summary>Mục mới nhất theo điểm giao (loại trong <paramref name="kinds"/>; null = mọi loại) của các tuần bắt đầu từ <paramref name="fromMonday"/>.</summary>
        public static async Task<Dictionary<Guid, Entry>> StateAsync(DatabaseContext db, IReadOnlyCollection<Guid> locationIds, DateTime fromMonday, IReadOnlyCollection<string>? kinds = null, DateTime? onlyMonday = null)
        {
            var map = new Dictionary<Guid, Entry>();
            if (locationIds.Count == 0)
            {
                return map;
            }
            DateTime since = fromMonday.AddDays(-35); // gửi khách tối đa ~2 tuần trước tuần ăn (gợi ý 14 ngày tới)
            var rows = await db.IntegrationLog.AsNoTracking().Where(l => l.OperationCode == Operation && l.RequestAt >= since && l.IdempotencyKey != null && !l.IsDeleted)
                .Select(l => new { l.IdempotencyKey, l.RequestAt, l.CreatedBy }).ToListAsync();
            foreach (var r in rows)
            {
                var p = r.IdempotencyKey!.Split(':');
                if (p.Length < 6 || !Guid.TryParseExact(p[1], "N", out Guid loc) || !locationIds.Contains(loc)
                    || !DateTime.TryParseExact(p[2], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime monday) || monday < fromMonday
                    || (onlyMonday != null && monday != onlyMonday.Value.Date) || (kinds != null && !kinds.Contains(p[3])))
                {
                    continue;
                }
                // Cùng giờ (hiếm – đồng hồ cố định / 2 thao tác cùng mili giây): bước sau thắng (SENT < EDIT < AGREE < AUTO).
                if (!map.TryGetValue(loc, out var cur) || monday > cur.Monday || (monday == cur.Monday && (r.RequestAt > cur.At || (r.RequestAt == cur.At && Rank(p[3]) > Rank(cur.Kind)))))
                {
                    map[loc] = new Entry(monday, p[3], p[4], r.RequestAt, r.CreatedBy);
                }
            }
            return map;
        }
    }
}

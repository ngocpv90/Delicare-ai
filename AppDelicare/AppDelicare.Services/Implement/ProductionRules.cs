using System.Globalization;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// T17 (Pilot P7) – quy tắc dùng chung của sản xuất theo mẻ (lớp tĩnh, không đăng ký DI, dùng DbContext / transaction của service gọi):
    /// chọn công thức, ảnh chụp định lượng, lịch ngược từ giờ xuất bếp, nguyên liệu của mẻ, trạng thái ATTP của mẻ, mẫu in Phiếu sản xuất.
    /// </summary>
    public static class ProductionRules
    {
        /// <summary>1 dòng định lượng trong ảnh chụp (cùng hình dạng <c>Recipe.SnapshotJson</c> của RecipeService.Lock).</summary>
        public sealed class SnapshotLine
        {
            public Guid IngredientId { get; set; }
            public decimal Quantity { get; set; }
            public Guid UnitId { get; set; }
            public decimal? WastePercent { get; set; }
            /// <summary>BIZ-1.1: % hao hụt chế biến (RecipeLine.ExpectedWasteRate). Ảnh chụp cũ không có → 0.</summary>
            public decimal? ExpectedWasteRate { get; set; }
            /// <summary>DLM-2 (D-230 d): tỷ lệ nở khi nấu (230 = 2,3 lần) – chỉ ghi khi có, ảnh chụp cũ không đổi.</summary>
            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public decimal? YieldPercent { get; set; }
            /// <summary>DLM-5 (D-230 r, x): định lượng theo công thức chuẩn khi <see cref="Quantity"/> đã cộng phần định lượng riêng đã duyệt.</summary>
            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public decimal? StandardQuantity { get; set; }
            [JsonIgnore]
            public decimal? CookPercent => WasteRules.CookPct(ExpectedWasteRate, YieldPercent);
            public int? SequenceNo { get; set; }
            /// <summary>UI-6.51 (D-137): nhóm thay thế / % tối đa của dòng (ảnh chụp cũ không có → không thay thế).</summary>
            public string? SubstituteGroup { get; set; }
            public decimal? MaxSharePct { get; set; }
            /// <summary>UI-6.51: dòng thay thế do kế hoạch mua quyết định cho ngày (phần định lượng chuyển từ dòng chuẩn).</summary>
            public bool Substituted { get; set; }
        }

        /// <summary>1 mẻ trong lịch: số phần, giờ bắt đầu / kết thúc kế hoạch.</summary>
        public readonly record struct ScheduledBatch(int Index, decimal Quantity, DateTime Start, DateTime End);

        /// <summary>Suất 1 món của 1 dòng đơn: Quantity = suất tính, Even = phần chưa cộng dự phòng; PerMeal = số phần món / suất ăn (MenuLine.PortionQty – DLM-5).</summary>
        public readonly record struct LinePortion(Guid DishId, decimal Quantity, decimal Even, decimal PerMeal = 1m);

        /// <summary>
        /// ORD-OPT-1.6 (D-74 e) – suất từng món của 1 dòng đơn, MỘT chỗ cho MRP (Calculate / TopUp), kế hoạch SX (DishDemandsAsync), chia ca (SplitByShiftAsync).
        /// <list type="bullet">
        /// <item>Dòng có <c>MenuOptionNo</c> (khách đăng ký theo lựa chọn): chỉ các món của lựa chọn đó (<c>MenuLine.SequenceNo</c>) × số suất dòng × <c>PortionQty</c> (trống = 1) – không chia đều;
        /// dự phòng <c>BusinessRules:MrpOptionQtyBufferPct</c> (mặc định 0).</item>
        /// <item>MENU-SET-4 (D-207 j): dòng không có lựa chọn (dự báo, đơn cũ, đơn chưa chọn) hoặc lựa chọn không còn trong thực đơn (→ <paramref name="optionMissing"/> = true)
        /// tính **hết vào LC1 – menu mặc định** (lựa chọn nhỏ nhất nếu thực đơn cũ không có LC1). Bỏ chia đều + dự phòng <c>MrpOptionBufferPct</c> (GAP-MRP-03 cũ – khóa cấu hình giữ, không dùng).</item>
        /// </list>
        /// <paramref name="menuLines"/>: MenuLine của thực đơn đúng thứ trong tuần. Không có món cho loại suất → danh sách rỗng.
        /// </summary>
        public static List<LinePortion> LinePortions(OrderLine line, IEnumerable<MenuLine> menuLines, BusinessRulesOptions rules, out bool optionMissing)
        {
            optionMissing = false;
            var result = new List<LinePortion>();
            if (line.MenuId == null)
            {
                return result;
            }
            var options = menuLines.Where(m => m.MenuId == line.MenuId && !m.IsDeleted
                    && string.Equals((m.MealType ?? string.Empty).Trim(), (line.MealType ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
                .GroupBy(m => m.SequenceNo is > 0 ? m.SequenceNo.Value : 1).ToList();
            if (options.Count == 0)
            {
                return result;
            }
            var option = line.MenuOptionNo is int optionNo ? options.FirstOrDefault(o => o.Key == optionNo) : null;
            if (line.MenuOptionNo != null && option == null)
            {
                optionMissing = true;
            }
            // Không chọn / lựa chọn không còn → LC1 (menu mặc định của ô).
            option ??= options.OrderBy(o => o.Key).First();
            decimal rate = Math.Max(0m, rules.MrpOptionQtyBufferPct) / 100m;
            foreach (var dish in option.GroupBy(m => m.DishId))
            {
                // Số phần món / suất = MenuLine.PortionQty (trống / ≤ 0 = 1) – vd bánh mì 2 cái / suất → 2.000 suất LC1 = 4.000 cái.
                decimal perMeal = dish.Sum(m => m.PortionQty is > 0 ? m.PortionQty.Value : 1m);
                decimal exact = line.Quantity * perMeal;
                result.Add(new LinePortion(dish.Key, exact * (1 + rate), exact, perMeal));
            }
            return result;
        }

        /// <summary>BE2.1: nhu cầu 1 món của 1 dòng đơn (đã quy ca – dòng chưa gán ca = ca mặc định).</summary>
        public sealed record DishDemand(Guid OrderId, Guid OrderLineId, Guid ShiftId, Guid DishId, decimal Quantity, string? MealType = null, int OptionNo = 1, decimal PerMeal = 1m);

        /// <summary>
        /// TDM-1 (D-224 l, m) – MỘT hàm "món sau đổi" cho kế hoạch sản xuất, MRP / nhu cầu mua, chia ca, tin báo khách: món của 1 dòng đơn =
        /// thực đơn đúng thứ (<paramref name="menuLines"/>) sau khi thay món theo các yêu cầu đổi <b>mọi suất</b> đã duyệt (đúng thực đơn, bữa, lựa chọn,
        /// đơn nếu có) – số suất lấy theo dòng đơn hiện tại nên suất tăng sau khi đổi vẫn dùng món mới. Yêu cầu đổi một phần (có số suất) áp sau bằng
        /// <see cref="ApplyMenuChanges"/>. Không có yêu cầu áp được → trả nguyên danh sách.
        /// </summary>
        public static IReadOnlyList<MenuLine> LinesAfterChanges(IReadOnlyList<MenuLine> menuLines, IReadOnlyCollection<MenuChange> changes, OrderLine line)
        {
            if (changes.Count == 0)
            {
                return menuLines;
            }
            string meal = (line.MealType ?? string.Empty).Trim();
            var full = changes.Where(c => c.AllPortions && (c.OrderId == null || c.OrderId == line.OrderId) && (c.MenuId == null || c.MenuId == line.MenuId)
                && string.Equals(c.MealType, meal, StringComparison.OrdinalIgnoreCase)).ToList();
            if (full.Count == 0)
            {
                return menuLines;
            }
            var result = new List<MenuLine>(menuLines.Count);
            foreach (var m in menuLines)
            {
                Guid dish = m.DishId;
                // NLC-3 (D-229 c): dòng chép theo menu chính / đồ uống cả ngày (tuần nhiều lựa chọn) đổi theo yêu cầu của lựa chọn 1.
                int option = m.Note is MenuService.InheritNote or MenuService.DrinkNote ? 1 : m.SequenceNo is > 0 ? m.SequenceNo.Value : 1;
                if (m.MenuId == line.MenuId && string.Equals((m.MealType ?? string.Empty).Trim(), meal, StringComparison.OrdinalIgnoreCase))
                {
                    // Áp lần lượt theo thứ tự duyệt (đổi X → Y rồi Y → Z ra Z).
                    foreach (var c in full.Where(c => (c.OptionNo ?? 1) == option))
                    {
                        if (c.OriginalDishId == dish)
                        {
                            dish = c.RequestedDishId;
                        }
                    }
                }
                result.Add(dish == m.DishId ? m : new MenuLine
                {
                    Id = m.Id, MenuId = m.MenuId, DishId = dish, MealType = m.MealType, SequenceNo = m.SequenceNo, PortionQty = m.PortionQty, IsRequired = m.IsRequired,
                    DayOfWeek = m.DayOfWeek, SortOrder = m.SortOrder, StandardQuantity = m.StandardQuantity, Note = m.Note, SourceMenuId = m.SourceMenuId,
                });
            }
            return result;
        }

        /// <summary>TDM-1: suất từng món của 1 dòng đơn sau đổi món (<see cref="LinesAfterChanges"/> rồi <see cref="LinePortions"/>).</summary>
        public static List<LinePortion> PortionsAfterChanges(OrderLine line, IReadOnlyList<MenuLine> menuLines, IReadOnlyCollection<MenuChange> changes, BusinessRulesOptions rules, out bool optionMissing)
            => LinePortions(line, LinesAfterChanges(menuLines, changes, line), rules, out optionMissing);

        /// <summary>
        /// BE2.1 – suất từng món theo dòng đơn của ngày (cùng công thức MRP T14 / T14.1 và T17.1 SplitByShiftAsync): đơn ở các trạng thái <paramref name="statuses"/>,
        /// dòng đơn × thực đơn (MenuLine cùng loại suất, thứ của ngày) theo lựa chọn của dòng – không chọn → LC1 (MENU-SET-4, <see cref="LinePortions"/>);
        /// ca = <c>OrderLine.ShiftId</c>, trống → <c>ProductionDefaultShiftCode</c>. Dòng không có thực đơn / thực đơn không có món cho thứ đó → bỏ qua (trả kèm danh sách dòng bỏ qua).
        /// </summary>
        public static async Task<(List<DishDemand> Demands, List<Order> Orders, List<OrderLine> Skipped, Shift? Fallback)> DishDemandsAsync(
            DatabaseContext db, DateTime date, IReadOnlyCollection<string> statuses, BusinessRulesOptions rules)
        {
            var r = await DishDemandsFullAsync(db, date, statuses, rules);
            return (r.Demands, r.Orders, r.Skipped, r.Fallback);
        }

        /// <summary>MKT-4 (D-227 k): như <see cref="DishDemandsAsync"/> và trả thêm dòng đơn + MenuLine của ngày (bảng tuần Đơn hàng theo ngày dùng cùng hàm món sau đổi).</summary>
        public static async Task<(List<DishDemand> Demands, List<Order> Orders, List<OrderLine> Skipped, Shift? Fallback, List<OrderLine> Lines, List<MenuLine> MenuLines)> DishDemandsFullAsync(
            DatabaseContext db, DateTime date, IReadOnlyCollection<string> statuses, BusinessRulesOptions rules)
        {
            var fallback = await db.Shift.AsNoTracking().FirstOrDefaultAsync(s => s.Code == rules.ProductionDefaultShiftCode && !s.IsDeleted);
            DateTime day = date.Date, next = day.AddDays(1);
            var orders = await db.Order.AsNoTracking().Where(o => !o.IsDeleted && o.MealDate >= day && o.MealDate < next && statuses.Contains(o.Status!)).ToListAsync();
            var orderIds = orders.Select(o => o.Id).ToList();
            var orderLines = await db.OrderLine.AsNoTracking().Where(l => orderIds.Contains(l.OrderId) && !l.IsDeleted && l.Quantity > 0).ToListAsync();
            var menuIds = orderLines.Where(l => l.MenuId != null).Select(l => l.MenuId!.Value).Distinct().ToList();
            int dayOfWeek = MenuService.MenuDayOf(day);
            var menuLines = await db.MenuLine.AsNoTracking().Where(m => menuIds.Contains(m.MenuId) && !m.IsDeleted && m.DayOfWeek == dayOfWeek).ToListAsync();
            var demands = new List<DishDemand>();
            var skipped = new List<OrderLine>();
            // BE2.2 + TDM-1: đổi món đã duyệt – đổi mọi suất thay món ngay trên thực đơn của dòng (đúng bữa / lựa chọn), đổi một phần áp sau.
            var changes = orderLines.Count == 0 ? [] : await ApprovedMenuChangesAsync(db, day);
            foreach (var line in orderLines)
            {
                Guid? shiftId = line.ShiftId ?? fallback?.Id;
                var portions = PortionsAfterChanges(line, menuLines, changes, rules, out _);
                if (shiftId == null || portions.Count == 0)
                {
                    skipped.Add(line);
                    continue;
                }
                foreach (var p in portions)
                {
                    demands.Add(new DishDemand(line.OrderId, line.Id, shiftId.Value, p.DishId, p.Quantity, OptionKey.Meal(line.MealType), OptionKey.Of(line, menuLines), p.PerMeal));
                }
            }
            if (changes.Count != 0)
            {
                demands = ApplyMenuChanges(demands, changes);
            }
            return (demands, orders, skipped, fallback, orderLines, menuLines);
        }

        /// <summary>BE2.2 (spec 6.4): yêu cầu đổi món Đã duyệt – đổi <see cref="Quantity"/> suất (null = tất cả) món cũ → món mới, trong phạm vi đơn / ca nếu có.</summary>
        /// <remarks>TDM-1: <see cref="MenuId"/> / <see cref="MealType"/> / <see cref="OptionNo"/> = phạm vi bữa (nhãn <see cref="MenuChangeScope"/>; yêu cầu cũ tự xác định khi món ở đúng 1 bữa);
        /// <see cref="AllPortions"/> = đổi mọi suất hiện có (bỏ qua <see cref="Quantity"/>).</remarks>
        public sealed record MenuChange(Guid? OrderId, Guid? ShiftId, Guid OriginalDishId, Guid RequestedDishId, decimal? Quantity,
            Guid? MenuId = null, string? MealType = null, int? OptionNo = null, bool AllPortions = false);

        /// <summary>TDM-1: khóa bữa / lựa chọn của nhu cầu (lựa chọn thực tế mà <see cref="LinePortions"/> dùng – không chọn / không còn → nhỏ nhất).</summary>
        public static class OptionKey
        {
            public static string Meal(string? mealType) => (mealType ?? string.Empty).Trim().ToUpperInvariant();

            public static int Of(OrderLine line, IEnumerable<MenuLine> menuLines)
            {
                var options = menuLines.Where(m => m.MenuId == line.MenuId && string.Equals((m.MealType ?? string.Empty).Trim(), (line.MealType ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
                    .Select(m => m.SequenceNo is > 0 ? m.SequenceNo.Value : 1).Distinct().ToList();
                if (line.MenuOptionNo is int o && options.Contains(o))
                {
                    return o;
                }
                return options.Count == 0 ? line.MenuOptionNo ?? 1 : options.Min();
            }
        }

        /// <summary>
        /// PLAN-E07-4 (UAT 13/12): vì sao ngày có đơn đã chốt mà kế hoạch không có món – kế hoạch / MRP chỉ dùng thực đơn chung <b>Đã công bố</b>
        /// (MenuAssignmentService.CommonMenuAsync). Trả null khi đã có thực đơn công bố (lý do khác – bấm Lập lại); ngược lại (câu lý do, việc cần làm).
        /// </summary>
        public static async Task<(string Reason, string Action)?> MenuGapAsync(DatabaseContext db, DateTime date)
        {
            DateTime day = date.Date;
            var menus = await db.Menu.AsNoTracking()
                .Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.Status != MenuStatus.Expired
                    && (m.EffectiveFrom == null || m.EffectiveFrom <= day) && (m.EffectiveTo == null || m.EffectiveTo >= day))
                .OrderByDescending(m => m.EffectiveFrom).ThenByDescending(m => m.CreatedDate)
                .Select(m => new { m.Code, m.Status, m.EffectiveFrom, m.EffectiveTo }).ToListAsync();
            if (menus.Any(m => m.Status == MenuStatus.Published))
            {
                return null;
            }
            if (menus.Count == 0)
            {
                return ($"Chưa có thực đơn tuần cho ngày {day:dd/MM}", "Kế hoạch lập thực đơn ở Kế hoạch kinh doanh › Thực đơn tuần → Gửi duyệt → COO Duyệt và Công bố → bấm Lập lại");
            }
            // PLAN-E07-4b: màn Thực đơn tuần không hiện mã NU-… → gọi theo tuần + nói rõ ai bấm gì.
            var m0 = menus[0];
            string week = m0.EffectiveFrom is { } f ? (m0.EffectiveTo is { } t ? $"tuần {f:dd/MM} – {t:dd/MM}" : $"từ {f:dd/MM}") : $"ngày {day:dd/MM}";
            bool approved = m0.Status == MenuStatus.Approved;
            string state = approved ? "đã duyệt nhưng chưa công bố" : "còn " + MenuStatus.Label(m0.Status).ToLowerInvariant();
            return ($"Thực đơn {week} {state} – kế hoạch chỉ dùng thực đơn đã công bố",
                approved ? $"COO bấm Công bố ở Kế hoạch kinh doanh › Thực đơn tuần ({week}) → bấm Lập lại"
                         : $"Kế hoạch xử lý hết ô Cần xử lý ở Kế hoạch kinh doanh › Thực đơn tuần ({week}) → Gửi duyệt → COO Duyệt và Công bố → bấm Lập lại");
        }

        /// <summary>BE2.2: yêu cầu đổi món Đã duyệt (MenuChangeRequest.RequestStatus = Approved) của ngày ăn, theo thứ tự duyệt.</summary>
        public static async Task<List<MenuChange>> ApprovedMenuChangesAsync(DatabaseContext db, DateTime date)
        {
            DateTime day = date.Date, next = day.AddDays(1);
            var rows = await db.MenuChangeRequest.AsNoTracking()
                .Where(r => !r.IsDeleted && r.RequestStatus == MenuChangeStatus.Approved && r.MealDate >= day && r.MealDate < next
                    && r.OriginalDishId != null && r.RequestedDishId != null)
                .ToListAsync();
            if (rows.Count == 0)
            {
                return [];
            }
            // TDM-1: yêu cầu cũ (không nhãn bữa) → bữa / lựa chọn duy nhất của món cũ trong thực đơn ngày đó; nhiều bữa → áp như cũ.
            List<MenuLine> dayLines = [];
            if (rows.Any(r => MenuChangeScope.Parse(r.Reason).MealType == null))
            {
                int dow = MenuService.MenuDayOf(day);
                var olds = rows.Select(r => r.OriginalDishId!.Value).Distinct().ToList();
                dayLines = await db.MenuLine.AsNoTracking().Where(m => !m.IsDeleted && m.DayOfWeek == dow && olds.Contains(m.DishId)).ToListAsync();
            }
            return [.. rows.OrderBy(r => r.ApprovedAt).ThenBy(r => r.RequestNo, StringComparer.Ordinal).Select(r =>
            {
                var (meal, option, all) = MenuChangeScope.Parse(r.Reason);
                if (meal == null && MenuChangeScope.ResolveLegacy(dayLines.Where(l => r.MenuId == null || l.MenuId == r.MenuId), r.MenuId, r.OriginalDishId!.Value) is { } spot)
                {
                    (meal, option) = (spot.MealType, spot.OptionNo);
                }
                return new MenuChange(r.OrderId, r.ShiftId, r.OriginalDishId!.Value, r.RequestedDishId!.Value, r.Quantity, r.MenuId, meal, option, all && meal != null);
            })];
        }

        /// <summary>
        /// BE2.2 (spec 6.4): áp yêu cầu đổi món đã duyệt lên nhu cầu món theo dòng đơn – lần lượt từng yêu cầu: lấy tối đa <c>Quantity</c> suất của món cũ
        /// (trong đơn / ca của yêu cầu nếu có, theo thứ tự dòng) chuyển sang món mới cùng đơn / dòng / ca. Không đủ suất món cũ → chuyển phần đang có (PROPOSED – D-51).
        /// Dùng chung cho kế hoạch sinh tự động, MRP, chia mẻ đóng gói, truy xuất → đổi món không bị mất khi tính lại.
        /// </summary>
        public static List<DishDemand> ApplyMenuChanges(IReadOnlyList<DishDemand> demands, IReadOnlyCollection<MenuChange> changes)
        {
            var result = demands.ToList();
            // TDM-1: đổi mọi suất đã áp trên thực đơn (LinesAfterChanges) – ở đây chỉ đổi một phần; có bữa → chỉ nhu cầu đúng bữa / lựa chọn.
            foreach (var change in changes.Where(c => !c.AllPortions))
            {
                decimal remaining = change.Quantity ?? decimal.MaxValue;
                int count = result.Count;
                for (int i = 0; i < count && remaining > 0; i++)
                {
                    var d = result[i];
                    if (d.DishId != change.OriginalDishId || d.Quantity <= 0 || (change.OrderId != null && d.OrderId != change.OrderId)
                        || (change.ShiftId != null && d.ShiftId != change.ShiftId)
                        || (change.MealType != null && d.MealType != null && (!string.Equals(d.MealType, change.MealType, StringComparison.OrdinalIgnoreCase) || (change.OptionNo != null && d.OptionNo != change.OptionNo))))
                    {
                        continue;
                    }
                    decimal moved = Math.Min(d.Quantity, remaining);
                    remaining -= moved;
                    result[i] = d with { Quantity = d.Quantity - moved };
                    result.Add(d with { DishId = change.RequestedDishId, Quantity = moved });
                }
            }
            return [.. result.Where(d => d.Quantity > 0)];
        }

        /// <summary>
        /// Lệnh SX hoàn thành khi mọi mẻ (kể cả mẻ đang xử lý) đã đóng gói / không đạt (ActualQty = Σ số đạt của mẻ đã đóng gói); kế hoạch Đã phát hành hoàn thành
        /// khi mọi lệnh hoàn thành. Không lưu (service gọi CommitAsync). T17 – chuyển từ ProductionBatchService để PackingOrderService dùng chung (BE2.1).
        /// </summary>
        public static async Task CompleteOrderIfDoneAsync(Data.Interface.IUnitOfWork uow, DateTime now, ProductionBatch current, ProductionOrder order)
        {
            var db = uow.DbContext;
            var others = await db.ProductionBatch.AsNoTracking().Where(b => b.ProductionOrderId == order.Id && !b.IsDeleted && b.Id != current.Id).ToListAsync();
            var all = others.Append(current).ToList();
            if (!all.All(b => ProductionBatchStatus.Closed.Contains(b.Status)))
            {
                return;
            }
            order.Status = ProductionOrderStatus.Completed;
            order.ActualQty = all.Where(b => b.Status == ProductionBatchStatus.Packed).Sum(b => b.AcceptedQty ?? b.ActualQuantity ?? b.ActualQty ?? 0m);
            order.ActualEndDate = now;
            uow.ProductionOrderRepository.Update(order);
            var plan = uow.ProductionPlanRepository.GetSingle(p => p.Id == order.ProductionPlanId && !p.IsDeleted);
            if (plan == null || plan.Status != ProductionPlanStatus.Released)
            {
                return;
            }
            bool otherOrdersDone = !await db.ProductionOrder.AsNoTracking()
                .AnyAsync(o => o.ProductionPlanId == plan.Id && !o.IsDeleted && o.Id != order.Id
                    && o.Status != ProductionOrderStatus.Completed && o.Status != ProductionOrderStatus.Closed && o.Status != ProductionOrderStatus.Cancelled);
            if (otherOrdersDone)
            {
                plan.Status = ProductionPlanStatus.Completed;
                uow.ProductionPlanRepository.Update(plan);
            }
        }

        public static string Day(DateTime date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        public static string Time(DateTime date) => date.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture);
        public static string Num(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
        /// <summary>SX-1.1b (PLAN-E07-1): số hiển thị cho người dùng – nhóm nghìn kiểu vi-VN (1.234,5).</summary>
        public static string NumVi(decimal value) => value.ToString("#,##0.####", CultureInfo.GetCultureInfo("vi-VN"));
        public static decimal Round4(decimal value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
        public static decimal Ceil4(decimal value) => Math.Ceiling(value * 10000m) / 10000m;

        /// <summary>
        /// Lịch ngược của 1 món (GAP-PRD-07 – anh chốt 2026-11-16): số mẻ N = ceil(phần ÷ năng lực mẻ) (năng lực trống = 1 mẻ), chia đều – số phần nguyên chia
        /// đều cho N mẻ, các mẻ đầu nhận phần dư (250 / 100 → 84, 83, 83), phần lẻ thập phân (nếu có) cộng vào mẻ cuối;
        /// các mẻ của món chạy nối tiếp, mẻ cuối kết thúc đúng <paramref name="cookEnd"/>; các món khác nhau chạy song song.
        /// </summary>
        public static List<ScheduledBatch> Schedule(decimal quantity, decimal? capacityPerBatch, int minutesPerBatch, DateTime cookEnd)
        {
            var result = new List<ScheduledBatch>();
            if (quantity <= 0)
            {
                return result;
            }
            decimal capacity = capacityPerBatch is > 0 ? capacityPerBatch.Value : quantity;
            int count = (int)Math.Ceiling(quantity / capacity);
            decimal whole = Math.Floor(quantity);
            decimal fraction = quantity - whole;
            decimal size = Math.Floor(whole / count);
            int extra = (int)(whole - size * count);
            for (int k = 1; k <= count; k++)
            {
                decimal qty = size + (k <= extra ? 1 : 0) + (k == count ? fraction : 0);
                DateTime end = cookEnd.AddMinutes(-(double)(minutesPerBatch * (count - k)));
                result.Add(new ScheduledBatch(k, Round4(qty), end.AddMinutes(-minutesPerBatch), end));
            }
            return result;
        }

        /// <summary>Phần của 1 ca trong kế hoạch ngày: ca + số phần từng dòng món (dòng kế hoạch) của ca.</summary>
        public sealed class ShiftPart
        {
            public Shift Shift { get; set; } = null!;
            public List<(ProductionPlanLine Line, decimal Quantity)> Lines { get; set; } = [];
            public decimal Portions => Lines.Sum(l => l.Quantity);
        }

        /// <summary>
        /// T17.1 (anh chốt 2026-11-16 – Pilot chạy 4 ca / ngày, kế hoạch MRP vẫn 1 KH- / ngày): chia số phần của từng dòng món theo ca.
        /// Tỉ lệ = suất của món theo ca, tính như MRP (T14 / T14.1) trên đơn Đã chốt / Đang SX của ngày: dòng đơn × thực đơn (MenuLine cùng loại suất, thứ của ngày),
        /// theo lựa chọn của dòng (không chọn → LC1 – <see cref="LinePortions"/>); ca = <c>OrderLine.ShiftId</c>, dòng chưa gán ca → ca mặc định <c>ProductionDefaultShiftCode</c>.
        /// Số phần dòng kế hoạch (đã duyệt) chia theo tỉ lệ đó (làm tròn 4 số lẻ, ca cuối nhận phần còn lại) – tổng luôn bằng dòng kế hoạch.
        /// Món không có nhu cầu trong đơn (dòng thêm tay) → ca mặc định (PROPOSED – BA/PO CONFIRM). Ca sắp theo giờ bắt đầu rồi mã.
        /// </summary>
        public static async Task<(List<ShiftPart> Parts, Shift? Fallback, List<string> Warnings, string? Error)> SplitByShiftAsync(
            DatabaseContext db, DateTime date, List<ProductionPlanLine> planLines, BusinessRulesOptions rules)
        {
            var warnings = new List<string>();
            var fallback = await db.Shift.AsNoTracking().FirstOrDefaultAsync(s => s.Code == rules.ProductionDefaultShiftCode && !s.IsDeleted);
            DateTime next = date.Date.AddDays(1);
            var orderIds = await db.Order.AsNoTracking()
                .Where(o => !o.IsDeleted && o.MealDate >= date.Date && o.MealDate < next && (o.Status == OrderStatus.Locked || o.Status == OrderStatus.InProduction))
                .Select(o => o.Id).ToListAsync();
            var orderLines = await db.OrderLine.AsNoTracking().Where(l => orderIds.Contains(l.OrderId) && !l.IsDeleted && l.Quantity > 0 && l.MenuId != null).ToListAsync();
            var menuIds = orderLines.Select(l => l.MenuId!.Value).Distinct().ToList();
            int dayOfWeek = MenuService.MenuDayOf(date.Date);
            var menuLines = await db.MenuLine.AsNoTracking().Where(m => menuIds.Contains(m.MenuId) && !m.IsDeleted && m.DayOfWeek == dayOfWeek).ToListAsync();
            // weights[món][ca] = suất của món trong ca (cùng công thức MRP – ProductionRules.LinePortions; TDM-1: món sau đổi mọi suất).
            var changes = orderLines.Count == 0 ? [] : await ApprovedMenuChangesAsync(db, date.Date);
            var weights = new Dictionary<Guid, Dictionary<Guid, decimal>>();
            int unassigned = 0;
            foreach (var line in orderLines)
            {
                Guid? shiftId = line.ShiftId ?? fallback?.Id;
                var portions = PortionsAfterChanges(line, menuLines, changes, rules, out _);
                if (shiftId == null || portions.Count == 0)
                {
                    continue;
                }
                if (line.ShiftId == null)
                {
                    unassigned++;
                }
                foreach (var p in portions)
                {
                    if (!weights.TryGetValue(p.DishId, out var byShift))
                    {
                        byShift = [];
                        weights[p.DishId] = byShift;
                    }
                    byShift[shiftId.Value] = byShift.GetValueOrDefault(shiftId.Value) + p.Quantity;
                }
            }
            if (unassigned > 0 && fallback != null)
            {
                warnings.Add(string.Format(ConstantHelper.Message.ReleaseLinesWithoutShift, unassigned, fallback.Code));
            }

            var split = new Dictionary<Guid, List<(ProductionPlanLine Line, decimal Quantity)>>();
            foreach (var planLine in planLines.Where(l => l.PlannedQuantity > 0))
            {
                var byShift = weights.GetValueOrDefault(planLine.DishId)?.Where(x => x.Value > 0).OrderBy(x => x.Key).ToList() ?? [];
                if (byShift.Count == 0)
                {
                    if (fallback == null)
                    {
                        return ([], null, warnings, ConstantHelper.Message.ShiftNotFound);
                    }
                    byShift = [new(fallback.Id, 1m)];
                }
                decimal total = byShift.Sum(x => x.Value), given = 0m;
                for (int i = 0; i < byShift.Count; i++)
                {
                    decimal qty = i == byShift.Count - 1 ? planLine.PlannedQuantity - given : Round4(planLine.PlannedQuantity * byShift[i].Value / total);
                    given += qty;
                    if (qty <= 0)
                    {
                        continue;
                    }
                    if (!split.TryGetValue(byShift[i].Key, out var list))
                    {
                        list = [];
                        split[byShift[i].Key] = list;
                    }
                    list.Add((planLine, qty));
                }
            }
            var shiftIds = split.Keys.ToList();
            var shifts = await db.Shift.AsNoTracking().Where(s => shiftIds.Contains(s.Id)).ToListAsync();
            var parts = shifts.OrderBy(s => s.StartTime ?? TimeSpan.MaxValue).ThenBy(s => s.Code)
                .Select(s => new ShiftPart { Shift = s, Lines = split[s.Id] }).ToList();
            return (parts, fallback, warnings, null);
        }

        /// <summary>
        /// Công thức dùng cho món tại ngày sản xuất – cùng thứ tự với MRP (T14): bản Locked / Obsolete đã khóa hiệu lực tại ngày → Locked + IsActive
        /// → Approved mới nhất (cảnh báo). Trả ảnh chụp định lượng: SnapshotJson của bản khóa, không có thì dòng RecipeLine hiện tại.
        /// </summary>
        /// <param name="dishPortionOn">KHT-ALL U30 (D-230 h): <c>BusinessRules:DishPortion:Enabled</c> – tắt thì bỏ tỷ lệ nở (<c>RecipeLine.YieldPercent</c>, D-230 d) để số nguyên liệu y như trước khi có DLM. Bắt buộc truyền để không chỗ gọi nào quên.</param>
        public static async Task<(Recipe? Recipe, bool Locked, List<SnapshotLine> Lines)> SelectRecipeAsync(DatabaseContext db, Guid dishId, DateTime date, bool dishPortionOn)
        {
            var mine = await db.Recipe.AsNoTracking()
                .Where(r => r.DishId == dishId && !r.IsDeleted
                    && (r.Status == RecipeStatus.Locked || r.Status == RecipeStatus.Obsolete || r.Status == RecipeStatus.Approved))
                .ToListAsync();
            var recipe = mine.Where(r => r.Status is RecipeStatus.Locked or RecipeStatus.Obsolete && r.LockedAt != null
                        && (r.EffectiveFrom == null || r.EffectiveFrom.Value.Date <= date) && (r.EffectiveTo == null || r.EffectiveTo.Value.Date >= date))
                    .OrderByDescending(r => r.Status == RecipeStatus.Locked).ThenByDescending(r => r.EffectiveFrom).ThenByDescending(r => r.VersionNo).FirstOrDefault()
                ?? mine.Where(r => r.Status == RecipeStatus.Locked && r.IsActive).OrderByDescending(r => r.VersionNo).FirstOrDefault();
            bool locked = recipe != null;
            recipe ??= mine.Where(r => r.Status == RecipeStatus.Approved).OrderByDescending(r => r.VersionNo).FirstOrDefault();
            if (recipe == null)
            {
                return (null, false, []);
            }
            var lines = locked ? ParseSnapshot(recipe.SnapshotJson) : [];
            if (lines.Count == 0)
            {
                lines = await db.RecipeLine.AsNoTracking().Where(l => l.RecipeId == recipe.Id && !l.IsDeleted)
                    .Select(l => new SnapshotLine { IngredientId = l.IngredientId, Quantity = l.Quantity, UnitId = l.UnitId != Guid.Empty ? l.UnitId : l.UomId, WastePercent = l.WastePercent, ExpectedWasteRate = l.ExpectedWasteRate, YieldPercent = l.YieldPercent, SequenceNo = l.SequenceNo, SubstituteGroup = l.SubstituteGroup, MaxSharePct = l.MaxSharePct })
                    .ToListAsync();
            }
            if (!dishPortionOn)
            {
                foreach (var l in lines)
                {
                    l.YieldPercent = null; // U30: tắt Định lượng → bỏ tỷ lệ nở (cả trong SnapshotJson của bản khóa)
                }
            }
            // UI-6.51 (D-137): áp quyết định thay thế ĐÃ LƯU của ngày (đúng tỷ lệ đã mua) – chưa có quyết định → giữ nguyên.
            lines = await PurchasePlan.SubstitutionRules.ApplyStoredAsync(db, date, dishId, lines);
            return (recipe, locked, lines);
        }

        public static List<SnapshotLine> ParseSnapshot(string? json)
        {
            if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith('['))
            {
                return [];
            }
            try
            {
                return JsonConvert.DeserializeObject<List<SnapshotLine>>(json) ?? [];
            }
            catch (JsonException)
            {
                return [];
            }
        }

        /// <summary>
        /// Giờ xuất bếp của (ngày, ca) – BUSINESS_RULES §6: giờ chốt giao của điểm giao − <c>TransportMinutesBeforeCutoff</c> (60′).
        /// Giờ chốt giao = giờ giao sớm nhất (<c>CustomerDeliveryLocation.DeliveryWindowFrom</c>) của các đơn Đã chốt / Đang SX trong ngày có dòng thuộc ca
        /// (dòng chưa gán ca thuộc ca mặc định <paramref name="fallbackShiftId"/>); không có thì giờ bắt đầu ca (<c>Shift.StartTime</c>) − 60′ – anh chốt 2026-11-16 (GAP-PRD-07).
        /// Nhập tay <paramref name="dispatchTime"/> → dùng luôn.
        /// </summary>
        public static async Task<(DateTime? DispatchAt, string Source)> ResolveDispatchAsync(DatabaseContext db, DateTime date, Shift shift, TimeSpan? dispatchTime, BusinessRulesOptions rules, Guid? fallbackShiftId = null)
        {
            if (dispatchTime != null)
            {
                return (date.Date + dispatchTime.Value, "Nhập tay");
            }
            DateTime next = date.Date.AddDays(1);
            var orders = await db.Order.AsNoTracking()
                .Where(o => !o.IsDeleted && o.MealDate >= date.Date && o.MealDate < next && (o.Status == OrderStatus.Locked || o.Status == OrderStatus.InProduction))
                .Select(o => new { o.Id, o.DeliveryLocationId }).ToListAsync();
            var orderIds = orders.Select(o => o.Id).ToList();
            // T17.1: dòng chưa gán ca thuộc ca mặc định (không còn tính cho mọi ca). Đơn có dòng ở nhiều ca: điểm giao chỉ có 1 khung giờ
            // → khung giờ đó không dùng cho ca nào (về giờ bắt đầu ca) – PROPOSED – BA/PO CONFIRM (GAP-PRD-01).
            var inShift = (await db.OrderLine.AsNoTracking()
                    .Where(l => orderIds.Contains(l.OrderId) && !l.IsDeleted && l.Quantity > 0)
                    .Select(l => new { l.OrderId, l.ShiftId }).ToListAsync())
                .GroupBy(l => l.OrderId)
                .Where(g => g.Select(l => l.ShiftId ?? fallbackShiftId).Distinct().Count() == 1 && (g.First().ShiftId ?? fallbackShiftId) == shift.Id)
                .Select(g => g.Key).ToHashSet();
            var locationIds = orders.Where(o => inShift.Contains(o.Id) && o.DeliveryLocationId != null).Select(o => o.DeliveryLocationId!.Value).Distinct().ToList();
            var windows = await db.CustomerDeliveryLocation.AsNoTracking()
                .Where(l => locationIds.Contains(l.Id) && l.DeliveryWindowFrom != null).Select(l => l.DeliveryWindowFrom!.Value).ToListAsync();
            if (windows.Count != 0)
            {
                return (date.Date + windows.Min() - TimeSpan.FromMinutes(rules.TransportMinutesBeforeCutoff), "Giờ giao sớm nhất của điểm giao");
            }
            if (shift.StartTime != null)
            {
                return (date.Date + shift.StartTime.Value - TimeSpan.FromMinutes(rules.TransportMinutesBeforeCutoff), "Giờ bắt đầu ca");
            }
            return (null, string.Empty);
        }

        /// <summary>
        /// Phiếu xuất của mẻ: MaterialIssue của lệnh SX có ghi số mẻ trong Note (không có cột ProductionBatchId – GAP-PRD-04)
        /// + KBEP-1 (D-194 gói 1): <b>phiếu xuất ca</b> của lệnh (<c>IssueKind = SHIFT</c>, lập theo lệnh, không số mẻ) – dùng chung cho mọi mẻ của lệnh,
        /// số của mẻ = số phiếu × <see cref="ShiftShareAsync"/> (một cách tính cho Kho + Bếp – xem <see cref="IssueSharesAsync"/>).
        /// </summary>
        public static IQueryable<MaterialIssue> IssuesOf(DatabaseContext db, ProductionBatch batch)
        {
            string number = batch.BatchNumber ?? batch.BatchNo ?? batch.Id.ToString();
            return db.MaterialIssue.AsNoTracking().Where(i => !i.IsDeleted && i.ProductionOrderId == batch.ProductionOrderId
                && ((i.Note != null && i.Note.Contains(number)) || i.IssueKind == MaterialIssueKind.Shift));
        }

        /// <summary>KBEP-1: tỷ lệ phiếu xuất ca của lệnh thuộc về mẻ = suất kế hoạch mẻ ÷ Σ suất kế hoạch các mẻ chưa hủy của lệnh (lệnh không có suất → chia đều).</summary>
        public static decimal ShiftShare(decimal mine, decimal total, int count)
            => total > 0 ? Math.Min(1m, Math.Max(0m, mine / total)) : count > 0 ? 1m / count : 1m;

        public static async Task<decimal> ShiftShareAsync(DatabaseContext db, ProductionBatch batch)
        {
            var planned = await db.ProductionBatch.AsNoTracking()
                .Where(b => b.ProductionOrderId == batch.ProductionOrderId && !b.IsDeleted && b.Status != ProductionBatchStatus.Cancelled)
                .Select(b => new { b.Id, Qty = b.PlannedQuantity ?? b.PlannedQty ?? 0m }).ToListAsync();
            if (batch.Status == ProductionBatchStatus.Cancelled || !planned.Any(p => p.Id == batch.Id))
            {
                return 0m;
            }
            return ShiftShare(batch.PlannedQuantity ?? batch.PlannedQty ?? 0m, planned.Sum(p => p.Qty), planned.Count);
        }

        /// <summary>KBEP-1: tỷ lệ từng phiếu của <see cref="IssuesOf"/> tính cho mẻ – phiếu riêng của mẻ = 1, phiếu xuất ca = <see cref="ShiftShareAsync"/>.</summary>
        public static async Task<Dictionary<Guid, decimal>> IssueSharesAsync(DatabaseContext db, ProductionBatch batch, IEnumerable<MaterialIssue> issues)
        {
            var result = new Dictionary<Guid, decimal>();
            decimal? share = null;
            foreach (var issue in issues)
            {
                if (issue.IssueKind == MaterialIssueKind.Shift)
                {
                    share ??= await ShiftShareAsync(db, batch);
                    result[issue.Id] = share.Value;
                }
                else
                {
                    result[issue.Id] = 1m;
                }
            }
            return result;
        }

        /// <summary>D-194 d ③: đơn vị đếm được (<c>UnitMeasure.DecimalPrecision = 0</c>) làm tròn lên số nguyên; đơn vị khác 4 số lẻ (Ceil4).</summary>
        public static decimal CeilForUnit(decimal quantity, bool countUnit) => countUnit ? Math.Ceiling(quantity) : Ceil4(quantity);

        /// <summary>Đơn vị đếm được (cái, hộp, hũ…) – <c>DecimalPrecision = 0</c>.</summary>
        public static async Task<HashSet<Guid>> CountUnitIdsAsync(DatabaseContext db)
            => [.. await db.UnitMeasure.AsNoTracking().Where(u => u.DecimalPrecision == 0).Select(u => u.Id).ToListAsync()];

        /// <summary>D-194 d ③: số lẻ ở đơn vị đếm được → câu báo lỗi (null = hợp lệ).</summary>
        public static string? FractionalCountError(decimal quantity, bool countUnit, string? itemName, string? unitName)
            => countUnit && quantity != Math.Floor(quantity)
                ? string.Format(ConstantHelper.Message.CountUnitFraction, itemName, quantity.ToString("#,##0.####", ViCulture), unitName)
                : null;

        private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

        /// <summary>
        /// D-194 d ③ (KBEP-1): kiểm số lẻ ở đơn vị đếm được cho danh sách (nguyên liệu, đơn vị, số) – đơn vị trống lấy đơn vị cơ bản của nguyên liệu.
        /// Trả câu lỗi đầu tiên (null = hợp lệ). Dùng cho phiếu xuất, nhận dư, dòng công thức.
        /// </summary>
        public static async Task<string?> CountFractionErrorAsync(DatabaseContext db, IEnumerable<(Guid IngredientId, Guid? UnitId, decimal Quantity)> rows)
        {
            var list = rows.Where(r => r.Quantity != Math.Floor(r.Quantity)).ToList();
            if (list.Count == 0)
            {
                return null;
            }
            var ingIds = list.Select(r => r.IngredientId).Distinct().ToList();
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).Select(i => new { i.Id, i.Name, Unit = i.BaseUnitId ?? i.BaseUomId }).ToDictionaryAsync(i => i.Id);
            var countUnits = await db.UnitMeasure.AsNoTracking().Where(u => u.DecimalPrecision == 0).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
            foreach (var r in list)
            {
                var ing = ings.GetValueOrDefault(r.IngredientId);
                Guid? unit = r.UnitId is { } u && u != Guid.Empty ? u : ing?.Unit;
                if (unit is { } id && countUnits.TryGetValue(id, out var unitName))
                {
                    return FractionalCountError(r.Quantity, true, ing?.Name, unitName);
                }
            }
            return null;
        }

        /// <summary>Nhiệt độ lõi đo gần nhất của mẻ (TemperatureLog CORE – sổ chỉ ghi thêm, lần đo sau thay lần trước).</summary>
        public static Task<TemperatureLog?> LastCoreAsync(DatabaseContext db, Guid batchId)
            => db.TemperatureLog.AsNoTracking()
                .Where(t => !t.IsDeleted && t.ProductionBatchId == batchId && t.MeasurementType == ProductionCode.CoreMeasurement)
                .OrderByDescending(t => t.MeasuredAt).ThenByDescending(t => t.CreatedDate).FirstOrDefaultAsync();

        /// <summary>Mục checklist SAMPLE_RETAINED (ưu tiên bộ PRD_BATCH đang hoạt động).</summary>
        public static async Task<FoodSafetyChecklistItem?> SampleItemAsync(DatabaseContext db)
        {
            var items = await db.FoodSafetyChecklistItem.AsNoTracking().Where(i => !i.IsDeleted && i.ItemCode == ProductionCode.SampleRetainedItem).ToListAsync();
            if (items.Count == 0)
            {
                return null;
            }
            var checklistIds = items.Select(i => i.ChecklistId).ToList();
            var checklists = await db.FoodSafetyChecklist.AsNoTracking().Where(c => checklistIds.Contains(c.Id) && !c.IsDeleted).ToDictionaryAsync(c => c.Id);
            return items.Where(i => checklists.ContainsKey(i.ChecklistId))
                .OrderByDescending(i => checklists[i.ChecklistId].Code == ProductionCode.BatchChecklist)
                .ThenByDescending(i => checklists[i.ChecklistId].Status != "Inactive")
                .ThenByDescending(i => checklists[i.ChecklistId].VersionNo)
                .FirstOrDefault();
        }

        /// <summary>
        /// UI-6.25 (D-106): lưu mẫu theo MÓN × CA = theo lệnh SX – lệnh đã có mẫu (mẻ bất kỳ của lệnh, kết quả PASS) → mọi mẻ của lệnh coi như đã lưu.
        /// Trả lệnh → (giờ lưu sớm nhất, số mẻ đã lưu).
        /// </summary>
        public static async Task<Dictionary<Guid, (DateTime At, string? BatchNumber)>> OrderSamplesAsync(DatabaseContext db, IReadOnlyCollection<Guid> orderIds)
        {
            if (orderIds.Count == 0)
            {
                return [];
            }
            var ids = orderIds.Distinct().ToList();
            var itemIds = await db.FoodSafetyChecklistItem.AsNoTracking().Where(i => i.ItemCode == ProductionCode.SampleRetainedItem).Select(i => i.Id).ToListAsync();
            var rows = await (from r in db.FoodSafetyChecklistResult.AsNoTracking()
                              join b in db.ProductionBatch.AsNoTracking() on r.ProductionBatchId equals b.Id
                              where !r.IsDeleted && itemIds.Contains(r.ChecklistItemId) && r.ResultCode == ProductionCode.ResultPass && ids.Contains(b.ProductionOrderId)
                              select new { b.ProductionOrderId, r.CheckedAt, Number = b.BatchNumber ?? b.BatchNo }).ToListAsync();
            return rows.GroupBy(r => r.ProductionOrderId).ToDictionary(g => g.Key, g => { var f = g.OrderBy(x => x.CheckedAt).First(); return (f.CheckedAt, f.Number); });
        }

        public static async Task<bool> OrderSampledAsync(DatabaseContext db, Guid productionOrderId) => (await OrderSamplesAsync(db, [productionOrderId])).Count != 0;

        public static async Task<List<FoodSafetyChecklistResult>> SamplesAsync(DatabaseContext db, Guid batchId)
        {
            var itemIds = await db.FoodSafetyChecklistItem.AsNoTracking().Where(i => i.ItemCode == ProductionCode.SampleRetainedItem).Select(i => i.Id).ToListAsync();
            return await db.FoodSafetyChecklistResult.AsNoTracking()
                .Where(r => !r.IsDeleted && r.ProductionBatchId == batchId && itemIds.Contains(r.ChecklistItemId) && r.ResultCode == ProductionCode.ResultPass)
                .OrderBy(r => r.CheckedAt).ToListAsync();
        }

        /// <summary>
        /// Điều kiện ATTP để mẻ đạt QC / đóng gói (BUSINESS_RULES §6): nhiệt độ lõi đo gần nhất ≥ <c>CoreTempMinC</c> (70 °C);
        /// đã lưu mẫu (nếu <c>ProductionRequireSampleBeforeRelease</c>); đã ghi sản lượng (khi <paramref name="needOutput"/>).
        /// </summary>
        public static async Task<List<string>> SafetyBlockersAsync(DatabaseContext db, ProductionBatch batch, BusinessRulesOptions rules, bool needOutput)
        {
            var blockers = new List<string>();
            // FIX-E2E-1.4 (#19): món "Chuẩn bị" không đo lõi, không lưu mẫu.
            bool prep = await IsPrepDishAsync(db, rules, batch.DishId);
            var core = prep ? null : await LastCoreAsync(db, batch.Id);
            if (!prep && core == null)
            {
                blockers.Add(ConstantHelper.Message.CoreTempMissing);
            }
            else if (core != null && core.TemperatureC < rules.CoreTempMinC)
            {
                blockers.Add(string.Format(ConstantHelper.Message.CoreTempBelow, Num(core.TemperatureC), Num(rules.CoreTempMinC)));
            }
            if (!prep && rules.ProductionRequireSampleBeforeRelease && !await OrderSampledAsync(db, batch.ProductionOrderId))
            {
                blockers.Add(ConstantHelper.Message.SampleMissing);
            }
            if (needOutput && !await db.ProductionOutput.AsNoTracking().AnyAsync(o => !o.IsDeleted && o.ProductionBatchId == batch.Id))
            {
                blockers.Add(ConstantHelper.Message.OutputMissing);
            }
            // BE2.5 (spec 9.2, PROPOSED D-54 d): tiêu chí ATTP trọng yếu KHÔNG ĐẠT gắn mẻ (kết quả mới nhất) → chặn tới khi kiểm lại ĐẠT.
            if (rules.CriticalFailHoldsBatchNow
                && (await FoodSafetyRules.OpenCriticalFailuresAsync(db, [batch.Id])).TryGetValue(batch.Id, out var critical))
            {
                blockers.Add(string.Format(ConstantHelper.Message.CriticalFailOpen, string.Join(", ", critical)));
            }
            return blockers;
        }

        /// <summary>
        /// Nguyên liệu của mẻ = định lượng (ảnh chụp trong lệnh SX) × phần kế hoạch của mẻ ÷ suất chuẩn công thức (StandardOutputQty, trống = BusinessRules 100)
        /// → lượng mua theo hao hụt 2 tầng (WasteRules – BIZ-1.1) – cùng công thức MRP. Số đã xuất = phiếu xuất Đã xuất của mẻ.
        /// </summary>
        public static async Task<List<ProductionMaterialModel>> MaterialsAsync(DatabaseContext db, ProductionOrder order, ProductionBatch batch, BusinessRulesOptions rules)
            => (await MaterialsManyAsync(db, [(order, batch)], rules)).GetValueOrDefault(batch.Id) ?? [];

        /// <summary>
        /// PERF-WASTE-1: <see cref="MaterialsAsync"/> cho nhiều mẻ một lượt – nạp công thức, nguyên liệu, đơn vị, phiếu xuất, dòng xuất, mẻ cùng lệnh, dạng sơ chế
        /// <b>một lần cho cả danh sách</b> (số câu truy vấn không tăng theo số mẻ), rồi tính từng mẻ bằng cùng một hàm <see cref="MaterialsOf"/>.
        /// </summary>
        public static async Task<Dictionary<Guid, List<ProductionMaterialModel>>> MaterialsManyAsync(DatabaseContext db, IReadOnlyCollection<(ProductionOrder Order, ProductionBatch Batch)> items, BusinessRulesOptions rules)
        {
            var result = new Dictionary<Guid, List<ProductionMaterialModel>>();
            if (items.Count == 0)
            {
                return result;
            }
            var orders = items.Select(x => x.Order).GroupBy(o => o.Id).ToDictionary(g => g.Key, g => g.First());
            var snapshots = orders.Values.ToDictionary(o => o.Id, o => ParseSnapshot(o.RecipeSnapshotJson));
            var recipeIds = orders.Values.Select(o => o.RecipeId).Distinct().ToList();
            var servingsOf = await db.Recipe.AsNoTracking().Where(r => recipeIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.StandardOutputQty);
            var ingredientIds = snapshots.Values.SelectMany(l => l.Select(x => x.IngredientId)).Distinct().ToList();
            var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var units = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
            var countUnits = await CountUnitIdsAsync(db);
            var orderIds = orders.Keys.ToList();
            // Phiếu Đã xuất của các lệnh – lọc theo mẻ trong bộ nhớ đúng điều kiện IssuesOf (Ghi chú chứa số mẻ, hoặc phiếu xuất ca).
            var issues = await db.MaterialIssue.AsNoTracking()
                .Where(i => !i.IsDeleted && orderIds.Contains(i.ProductionOrderId) && i.Status == MaterialIssueStatus.Issued && (i.Note != null || i.IssueKind == MaterialIssueKind.Shift)).ToListAsync();
            var issueIds = issues.Select(i => i.Id).ToList();
            var issuedLines = (await db.MaterialIssueLine.AsNoTracking().Where(l => issueIds.Contains(l.MaterialIssueId) && !l.IsDeleted).ToListAsync())
                .ToLookup(l => l.MaterialIssueId);
            // Mẻ chưa hủy của từng lệnh – tỷ lệ phiếu xuất ca (ShiftShareAsync).
            var planned = (await db.ProductionBatch.AsNoTracking()
                    .Where(b => orderIds.Contains(b.ProductionOrderId) && !b.IsDeleted && b.Status != ProductionBatchStatus.Cancelled)
                    .Select(b => new { b.Id, b.ProductionOrderId, Qty = b.PlannedQuantity ?? b.PlannedQty ?? 0m }).ToListAsync())
                .ToLookup(b => b.ProductionOrderId);
            // Dạng sơ chế theo ngày kế hoạch của lệnh (LoadAsync tính riêng từng mã – gộp mã của cùng ngày cho kết quả như gọi lẻ).
            bool roll = PrepDemandRules.IssueRollsToRoot(rules);
            var prepByDate = new Dictionary<DateTime, Dictionary<Guid, PrepDemandRules.PrepForm>>();
            foreach (var g in orders.Values.GroupBy(o => o.PlannedStartDate.Date))
            {
                prepByDate[g.Key] = await PrepDemandRules.LoadAsync(db, g.SelectMany(o => snapshots[o.Id].Select(l => l.IngredientId)), rules, g.Key);
            }
            var rootIds = prepByDate.Values.SelectMany(p => p.Values.Select(x => x.RootId)).Where(id => !ingredients.ContainsKey(id)).Distinct().ToList();
            foreach (var root in await db.Ingredient.AsNoTracking().Where(i => rootIds.Contains(i.Id)).ToListAsync())
            {
                ingredients[root.Id] = root;
            }
            foreach (var (order, batch) in items)
            {
                string number = batch.BatchNumber ?? batch.BatchNo ?? batch.Id.ToString();
                var mine = issues.Where(i => i.ProductionOrderId == batch.ProductionOrderId
                    && ((i.Note != null && i.Note.Contains(number, StringComparison.OrdinalIgnoreCase)) || i.IssueKind == MaterialIssueKind.Shift)).ToList();
                decimal? shift = null;
                var shares = new Dictionary<Guid, decimal>();
                foreach (var issue in mine)
                {
                    if (issue.IssueKind == MaterialIssueKind.Shift)
                    {
                        shift ??= ShiftShareOf(batch, [.. planned[batch.ProductionOrderId].Select(p => (p.Id, p.Qty))]);
                        shares[issue.Id] = shift.Value;
                    }
                    else
                    {
                        shares[issue.Id] = 1m;
                    }
                }
                var issued = mine.SelectMany(i => issuedLines[i.Id]).ToList();
                decimal servings = servingsOf.GetValueOrDefault(order.RecipeId) is > 0 and { } so ? so : rules.RecipeStandardServings;
                result[batch.Id] = MaterialsOf(snapshots[order.Id], servings, batch.PlannedQuantity ?? batch.PlannedQty ?? 0m, ingredients, units, countUnits, issued, shares,
                    prepByDate[order.PlannedStartDate.Date], roll);
            }
            return result;
        }

        /// <summary>PERF-WASTE-1: tỷ lệ phiếu xuất ca của mẻ khi đã có sẵn danh sách mẻ chưa hủy của lệnh – cùng quy tắc <see cref="ShiftShareAsync"/>.</summary>
        private static decimal ShiftShareOf(ProductionBatch batch, List<(Guid Id, decimal Qty)> planned)
            => batch.Status == ProductionBatchStatus.Cancelled || !planned.Any(p => p.Id == batch.Id)
                ? 0m
                : ShiftShare(batch.PlannedQuantity ?? batch.PlannedQty ?? 0m, planned.Sum(p => p.Qty), planned.Count);

        /// <summary>Tính nguyên liệu một mẻ từ dữ liệu đã nạp (không truy vấn DB).</summary>
        private static List<ProductionMaterialModel> MaterialsOf(List<SnapshotLine> lines, decimal servings, decimal portions, Dictionary<Guid, Ingredient> ingredients,
            Dictionary<Guid, string?> units, HashSet<Guid> countUnits, List<MaterialIssueLine> issued, Dictionary<Guid, decimal> shares,
            Dictionary<Guid, PrepDemandRules.PrepForm> prepForms, bool roll)
        {
            var needs = lines.Where(l => l.Quantity > 0).Select(l =>
            {
                var (id, gross) = PrepDemandRules.Need(l.IngredientId, l.Quantity * portions / servings, l.WastePercent, l.CookPercent, ingredients.GetValueOrDefault(l.IngredientId), prepForms, roll);
                var form = prepForms.GetValueOrDefault(l.IngredientId);
                decimal? waste = form == null ? l.WastePercent ?? ingredients.GetValueOrDefault(l.IngredientId)?.StandardWastePercent ?? 0m : roll ? PrepDemandRules.LossPct(form, l.WastePercent) ?? 0m : 0m;
                return (Line: l, Id: id, Gross: gross, Waste: waste ?? 0m);
            }).ToList();
            var result = new List<ProductionMaterialModel>();
            foreach (var group in needs.GroupBy(n => (IngredientId: n.Id, n.Line.UnitId)))
            {
                var ingredient = ingredients.GetValueOrDefault(group.Key.IngredientId);
                decimal waste = group.First().Waste;
                decimal perServing = group.Sum(n => n.Line.StandardQuantity ?? n.Line.Quantity) / servings; // DLM-5: định lượng chuẩn 1 suất, số cần đã gồm phần riêng
                var mineIssued = issued.Where(l => l.IngredientId == group.Key.IngredientId).ToList();
                result.Add(new ProductionMaterialModel
                {
                    IngredientId = group.Key.IngredientId,
                    IngredientCode = ingredient?.Code,
                    IngredientName = ingredient?.Name,
                    QuantityPerServing = Round4(perServing),
                    RecipeUnitId = group.Key.UnitId,
                    RecipeUnitName = units.GetValueOrDefault(group.Key.UnitId),
                    WastePercent = waste,
                    RequiredQuantity = CeilForUnit(group.Sum(n => n.Gross), countUnits.Contains(group.Key.UnitId)),
                    IssuedQuantity = Round4(mineIssued.Sum(l => l.Quantity * shares.GetValueOrDefault(l.MaterialIssueId, 1m))),
                    IssuedUnitName = mineIssued.Count == 0 ? null : units.GetValueOrDefault(mineIssued[0].UnitId),
                });
            }
            return [.. result.OrderBy(m => m.IngredientName)];
        }

        /// <summary>Thông tin tóm tắt lệnh SX (món, công thức, ca, số mẻ).</summary>
        public static async Task<List<ProductionOrderBriefModel>> OrderBriefsAsync(DatabaseContext db, List<ProductionOrder> orders)
        {
            var ids = orders.Select(o => o.Id).ToList();
            var dishIds = orders.Select(o => o.DishId).Distinct().ToList();
            var recipeIds = orders.Select(o => o.RecipeId).Distinct().ToList();
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            var recipes = await db.Recipe.AsNoTracking().Where(r => recipeIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
            var shifts = await db.Shift.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Code);
            var batchCounts = await db.ProductionBatch.AsNoTracking().Where(b => ids.Contains(b.ProductionOrderId) && !b.IsDeleted)
                .GroupBy(b => b.ProductionOrderId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
            return [.. orders.Select(o => new ProductionOrderBriefModel
            {
                Id = o.Id,
                ProductionOrderNumber = o.ProductionOrderNumber ?? o.ProductionOrderNo,
                DishId = o.DishId,
                DishName = dishes.GetValueOrDefault(o.DishId),
                RecipeId = o.RecipeId,
                RecipeVersion = recipes.GetValueOrDefault(o.RecipeId) is { } r ? r.VersionCode ?? "v" + r.VersionNo.ToString(CultureInfo.InvariantCulture) : null,
                ShiftId = o.ShiftId,
                ShiftCode = o.ShiftId != null ? shifts.GetValueOrDefault(o.ShiftId.Value) : null,
                ProductionLineId = o.ProductionLineId,
                PlannedQuantity = o.PlannedQty,
                ActualQuantity = o.ActualQty,
                PlannedStartDate = o.PlannedStartDate,
                PlannedEndDate = o.EndTime,
                Status = o.Status,
                StatusName = ProductionOrderStatus.Label(o.Status),
                BatchCount = batchCounts.GetValueOrDefault(o.Id),
            }).OrderBy(o => o.PlannedStartDate).ThenBy(o => o.DishName)];
        }

        /// <summary>
        /// FIX-E2E-1.4 (#19, D-163 c): món "Chuẩn bị" (trái cây, sữa, đồ đóng gói…) = nhóm món (hoặc nhóm cha) gắn dây chuyền có mã trong
        /// <c>BusinessRules:PrepProductionLineCodes</c> (mã dây chuyền do người đặt – G2, ổn định giữa các môi trường). Không đo nhiệt độ lõi, không lưu mẫu.
        /// Không thêm cột – dùng thuộc tính sẵn có DishCategory.ProductionLineId. PROPOSED – BA/PO CONFIRM.
        /// </summary>
        public static async Task<HashSet<Guid>> PrepDishesAsync(DatabaseContext db, BusinessRulesOptions rules, IEnumerable<Guid> dishIds)
        {
            var codes = (rules.PrepProductionLineCodes ?? []).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).ToList();
            var ids = dishIds.Distinct().ToList();
            if (codes.Count == 0 || ids.Count == 0)
            {
                return [];
            }
            var lineIds = await db.ProductionLine.AsNoTracking().Where(l => !l.IsDeleted && codes.Contains(l.Code!)).Select(l => l.Id).ToListAsync();
            if (lineIds.Count == 0)
            {
                return [];
            }
            var dishes = await db.Dish.AsNoTracking().Where(d => ids.Contains(d.Id)).Select(d => new { d.Id, Cat = d.DishCategoryId ?? d.CategoryId }).ToListAsync();
            var cats = await db.DishCategory.AsNoTracking().Where(c => !c.IsDeleted).Select(c => new { c.Id, c.ParentId, c.ProductionLineId }).ToDictionaryAsync(c => c.Id);
            bool Prep(Guid? cat)
            {
                for (int depth = 0; cat is { } id && depth < 5 && cats.TryGetValue(id, out var c); depth++)
                {
                    if (c.ProductionLineId is { } line)
                    {
                        return lineIds.Contains(line);
                    }
                    cat = c.ParentId;
                }
                return false;
            }
            return [.. dishes.Where(d => Prep(d.Cat)).Select(d => d.Id)];
        }

        public static async Task<bool> IsPrepDishAsync(DatabaseContext db, BusinessRulesOptions rules, Guid dishId)
            => (await PrepDishesAsync(db, rules, [dishId])).Contains(dishId);

        /// <summary>Thông tin tóm tắt mẻ cho bảng điều độ: giờ kế hoạch / thực tế, nhiệt độ lõi gần nhất, lưu mẫu, đã xuất NL.</summary>
        public static async Task<List<ProductionBatchBriefModel>> BatchBriefsAsync(DatabaseContext db, List<ProductionBatch> batches, BusinessRulesOptions rules, DateTime? now = null)
        {
            var ids = batches.Select(b => b.Id).ToList();
            var orderIds = batches.Select(b => b.ProductionOrderId).Distinct().ToList();
            var orders = await db.ProductionOrder.AsNoTracking().Where(o => orderIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
            var dishIds = batches.Select(b => b.DishId).Distinct().ToList();
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            var shifts = await db.Shift.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Code);
            var lines = await db.ProductionLine.AsNoTracking().ToDictionaryAsync(l => l.Id, l => l.Name);
            var temps = (await db.TemperatureLog.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.ProductionBatchId != null && ids.Contains(t.ProductionBatchId.Value) && t.MeasurementType == ProductionCode.CoreMeasurement)
                    .ToListAsync())
                .GroupBy(t => t.ProductionBatchId!.Value)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(t => t.MeasuredAt).ThenByDescending(t => t.CreatedDate).First());
            // UI-6.25 (D-106): lưu mẫu theo món × ca (lệnh SX).
            var sampled = await OrderSamplesAsync(db, orderIds);
            var prepDishes = await PrepDishesAsync(db, rules, dishIds);
            var issues = await db.MaterialIssue.AsNoTracking()
                .Where(i => !i.IsDeleted && orderIds.Contains(i.ProductionOrderId) && i.Status == MaterialIssueStatus.Issued && i.Note != null)
                .Select(i => new { i.ProductionOrderId, i.Note }).ToListAsync();
            return [.. batches.Select(b =>
            {
                var order = orders.GetValueOrDefault(b.ProductionOrderId);
                var core = temps.GetValueOrDefault(b.Id);
                string number = b.BatchNumber ?? b.BatchNo ?? b.Id.ToString();
                return new ProductionBatchBriefModel
                {
                    Id = b.Id,
                    PriorityLabel = order?.SourceOrderId != null // GAP-COL-1 P2: lệnh bổ sung sau chốt (cột thay thẻ [BO_SUNG:])
                        ? (order.Note?.Contains("Đơn bù", StringComparison.Ordinal) == true ? "🔴 Đơn bù" : "🔴 Bổ sung sau chốt") : null,
                    BatchNumber = b.BatchNumber ?? b.BatchNo,
                    ProductionOrderId = b.ProductionOrderId,
                    ProductionOrderNumber = order?.ProductionOrderNumber ?? order?.ProductionOrderNo,
                    DishId = b.DishId,
                    DishName = dishes.GetValueOrDefault(b.DishId),
                    ShiftId = order?.ShiftId,
                    ShiftCode = order?.ShiftId != null ? shifts.GetValueOrDefault(order.ShiftId.Value) : null,
                    ProductionLineId = order?.ProductionLineId,
                    ProductionLineName = order?.ProductionLineId != null ? lines.GetValueOrDefault(order.ProductionLineId.Value) : null,
                    PlannedQuantity = b.PlannedQuantity ?? b.PlannedQty ?? 0m,
                    ActualQuantity = b.ActualQuantity ?? b.ActualQty,
                    AcceptedQuantity = b.AcceptedQty,
                    PlannedStart = b.StartDate,
                    PlannedEnd = b.EndDate,
                    ActualStart = b.StartTime,
                    ActualEnd = b.EndTime,
                    Status = b.Status,
                    StatusName = ProductionBatchStatus.Label(b.Status),
                    QcStatus = b.QcStatus ?? b.QualityStatus,
                    LastCoreTemperatureC = core?.TemperatureC,
                    CoreTemperatureOk = core == null ? null : core.TemperatureC >= rules.CoreTempMinC,
                    SampleRetained = sampled.ContainsKey(b.ProductionOrderId),
                    SampleRetainedAt = sampled.TryGetValue(b.ProductionOrderId, out var smp) ? smp.At : null,
                    IsPrep = prepDishes.Contains(b.DishId),
                    MaterialIssued = issues.Any(i => i.ProductionOrderId == b.ProductionOrderId && i.Note!.Contains(number)),
                    IsExtra = order?.Note?.Contains("Nấu thêm " + number, StringComparison.Ordinal) == true,
                    WasteMeals = b.WasteQty,
                    LateStart = now is { } n1 && b.Status == ProductionBatchStatus.Planned && n1 > b.StartDate.AddMinutes(rules.BatchLateStartMinutes),
                    LateFinish = now is { } n2 && b.Status == ProductionBatchStatus.Cooking && b.EndDate is { } pe && n2 > pe.AddMinutes(rules.BatchLateStartMinutes),
                    QcWaitLong = now is { } n3 && b.Status == ProductionBatchStatus.QcPending && b.EndTime is { } et && n3 > et.AddMinutes(rules.BatchQcWaitWarnMinutes),
                };
            }).OrderBy(b => b.PlannedStart).ThenBy(b => b.BatchNumber)];
        }

        /// <summary>1 nhóm in trên Phiếu sản xuất: 1 mẻ + nguyên liệu.</summary>
        public sealed class SheetBatch
        {
            public string? ShiftName { get; set; }
            public string? DishName { get; set; }
            public string? BatchNumber { get; set; }
            public decimal PlannedQuantity { get; set; }
            public decimal? ActualQuantity { get; set; }
            public DateTime PlannedStart { get; set; }
            public DateTime? PlannedEnd { get; set; }
            public List<ProductionMaterialModel> Materials { get; set; } = [];
        }

        /// <summary>
        /// T17 – mẫu in "Phiếu sản xuất" (.xlsx, ClosedXML) theo bố cục file thật <c>Menu/Phieu san xuat.xlsx</c> (BUSINESS_DOCS.md – chỉ lấy cấu trúc tiêu đề,
        /// không chép dữ liệu): tên pháp nhân, "Số suất order" / "Số suất thực tế", PHIẾU SẢN XUẤT, Thứ – ngày; bảng Buổi | Tên món | Tên nguyên liệu | ĐVT |
        /// Số lượng (Định mức / SL cần / Thực xuất / Xuất thêm / Lý do) | SC ký nhận | Sơ chế (SL sau sơ chế / Tiêu hao / Trả về) | Bếp ký nhận | Ghi chú.
        /// Định mức theo đơn vị công thức (cột ĐVT), thực xuất theo đơn vị tồn kho (ghi chú nếu khác).
        /// </summary>
        public static byte[] BuildProductionSheet(string? companyName, DateTime productionDate, string subtitle, List<SheetBatch> batches)
        {
            const string brand = "#91AF42";
            const int lastCol = 15;
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Phieu san xuat");
            ws.Cell(1, 1).Value = companyName ?? "DELICARE";
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Cell(1, 11).Value = "Số suất order:";
            ws.Cell(1, 13).Value = batches.Sum(b => b.PlannedQuantity);
            ws.Cell(2, 11).Value = "Số suất thực tế:";
            if (batches.Any(b => b.ActualQuantity != null))
            {
                ws.Cell(2, 13).Value = batches.Sum(b => b.ActualQuantity ?? 0m);
            }
            ws.Range(3, 1, 3, lastCol).Merge().Value = "PHIẾU SẢN XUẤT";
            ws.Range(3, 1, 3, lastCol).Style.Font.SetBold().Font.SetFontSize(16).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            int dow = MenuService.MenuDayOf(productionDate);
            string thu = dow == 7 ? "Chủ nhật" : "Thứ " + (dow + 1).ToString(CultureInfo.InvariantCulture);
            ws.Range(4, 1, 4, lastCol).Merge().Value = $"{thu}, ngày {productionDate:dd} tháng {productionDate:MM} năm {productionDate:yyyy} – {subtitle}";
            ws.Range(4, 1, 4, lastCol).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Font.SetItalic();

            int head = 6;
            ws.Range(head, 1, head + 1, 1).Merge().Value = "Buổi";
            ws.Range(head, 2, head + 1, 2).Merge().Value = "Tên món";
            ws.Range(head, 3, head + 1, 3).Merge().Value = "Tên nguyên liệu";
            ws.Range(head, 4, head + 1, 4).Merge().Value = "ĐVT";
            ws.Range(head, 5, head, 9).Merge().Value = "Số lượng";
            ws.Cell(head + 1, 5).Value = "Định mức\n(/suất)";
            ws.Cell(head + 1, 6).Value = "SL cần";
            ws.Cell(head + 1, 7).Value = "Thực xuất";
            ws.Cell(head + 1, 8).Value = "Xuất thêm";
            ws.Cell(head + 1, 9).Value = "Lý do";
            ws.Range(head, 10, head + 1, 10).Merge().Value = "SC ký nhận";
            ws.Range(head, 11, head, 13).Merge().Value = "Sơ chế";
            ws.Cell(head + 1, 11).Value = "Số lượng\nsau sơ chế";
            ws.Cell(head + 1, 12).Value = "Tiêu hao";
            ws.Cell(head + 1, 13).Value = "Trả về";
            ws.Range(head, 14, head + 1, 14).Merge().Value = "Bếp ký nhận";
            ws.Range(head, 15, head + 1, 15).Merge().Value = "Ghi chú";
            ws.Range(head, 1, head + 1, lastCol).Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(XLColor.FromHtml(brand))
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Alignment.SetVertical(XLAlignmentVerticalValues.Center).Alignment.SetWrapText(true);

            int row = head + 1;
            foreach (var batch in batches)
            {
                int start = row + 1;
                var materials = batch.Materials.Count == 0 ? [new ProductionMaterialModel()] : batch.Materials;
                foreach (var m in materials)
                {
                    row++;
                    ws.Cell(row, 3).Value = m.IngredientName ?? string.Empty;
                    ws.Cell(row, 4).Value = m.RecipeUnitName ?? string.Empty;
                    if (m.IngredientId != Guid.Empty)
                    {
                        ws.Cell(row, 5).Value = m.QuantityPerServing;
                        ws.Cell(row, 6).Value = m.RequiredQuantity;
                        if (m.IssuedQuantity != 0)
                        {
                            ws.Cell(row, 7).Value = m.IssuedQuantity;
                        }
                        if (m.IssuedUnitName != null && m.IssuedUnitName != m.RecipeUnitName)
                        {
                            ws.Cell(row, 15).Value = $"Thực xuất theo {m.IssuedUnitName}";
                        }
                    }
                }
                ws.Range(start, 1, row, 1).Merge().Value = batch.ShiftName ?? string.Empty;
                ws.Range(start, 2, row, 2).Merge().Value = $"{batch.DishName}\n{batch.BatchNumber} – {Num(batch.PlannedQuantity)} phần\n"
                    + $"{batch.PlannedStart:HH:mm}" + (batch.PlannedEnd != null ? $"–{batch.PlannedEnd:HH:mm}" : string.Empty);
                ws.Range(start, 1, row, 2).Style.Alignment.SetVertical(XLAlignmentVerticalValues.Top).Alignment.SetWrapText(true);
            }
            ws.Range(head, 1, row, lastCol).Style.Border.SetInsideBorder(XLBorderStyleValues.Thin).Border.SetOutsideBorder(XLBorderStyleValues.Thin);
            if (row > head + 1)
            {
                ws.Range(head + 2, 5, row, 8).Style.NumberFormat.Format = "#,##0.####";
            }
            row += 2;
            ws.Range(row, 1, row, 4).Merge().Value = "Người lập phiếu";
            ws.Range(row, 6, row, 9).Merge().Value = "Nhân viên kho";
            ws.Range(row, 11, row, 15).Merge().Value = "Bếp trưởng";
            ws.Range(row, 1, row, lastCol).Style.Font.SetBold().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            ws.Column(1).Width = 10;
            ws.Column(2).Width = 26;
            ws.Column(3).Width = 28;
            ws.Column(4).Width = 8;
            for (int c = 5; c <= 14; c++)
            {
                ws.Column(c).Width = 11;
            }
            ws.Column(9).Width = 16;
            ws.Column(15).Width = 24;
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.FitToPages(1, 0);
            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            return stream.ToArray();
        }

        /// <summary>Dữ liệu in Phiếu sản xuất cho các mẻ (theo giờ bắt đầu): ca, món, số mẻ, nguyên liệu cần / đã xuất.</summary>
        public static async Task<List<SheetBatch>> SheetBatchesAsync(DatabaseContext db, List<ProductionOrder> orders, List<ProductionBatch> batches, BusinessRulesOptions rules)
        {
            var shifts = await db.Shift.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
            var dishIds = batches.Select(b => b.DishId).Distinct().ToList();
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            var result = new List<SheetBatch>();
            var matsOf = await MaterialsManyAsync(db, [.. batches.Select(b => (orders.First(o => o.Id == b.ProductionOrderId), b))], rules); // PERF-WASTE-1
            foreach (var batch in batches.OrderBy(b => b.StartDate).ThenBy(b => b.BatchNumber))
            {
                var order = orders.First(o => o.Id == batch.ProductionOrderId);
                result.Add(new SheetBatch
                {
                    ShiftName = order.ShiftId != null ? shifts.GetValueOrDefault(order.ShiftId.Value) : null,
                    DishName = dishes.GetValueOrDefault(batch.DishId),
                    BatchNumber = batch.BatchNumber ?? batch.BatchNo,
                    PlannedQuantity = batch.PlannedQuantity ?? batch.PlannedQty ?? 0m,
                    ActualQuantity = batch.ActualQuantity ?? batch.ActualQty,
                    PlannedStart = batch.StartDate,
                    PlannedEnd = batch.EndDate,
                    Materials = matsOf.GetValueOrDefault(batch.Id) ?? [],
                });
            }
            return result;
        }

        /// <summary>Cộng số thứ tự vào mã đã sinh (NN / NNNN cuối mã) – sinh nhiều mã trong cùng transaction (khóa sp_getapplock giữ tới khi commit).</summary>
        public static string Increment(string number, int add)
        {
            int dash = number.LastIndexOf('-');
            string tail = number[(dash + 1)..];
            int n = int.Parse(tail, CultureInfo.InvariantCulture) + add;
            return number[..(dash + 1)] + n.ToString(new string('0', tail.Length), CultureInfo.InvariantCulture);
        }

        /// <summary>Đơn vị tồn kho của nguyên liệu tại kho: đơn vị dòng tồn đang có, không có thì đơn vị cơ sở.</summary>
        public static async Task<Guid?> StockUnitAsync(DatabaseContext db, Guid warehouseId, Ingredient ingredient)
        {
            var unit = await db.InventoryBalance.AsNoTracking()
                .Where(b => !b.IsDeleted && b.WarehouseId == warehouseId && b.IngredientId == ingredient.Id && b.OnHandQuantity > 0)
                .OrderByDescending(b => b.AvailableQuantity).Select(b => (Guid?)b.UnitId).FirstOrDefaultAsync();
            return unit ?? (ingredient.BaseUnitId is { } b && b != Guid.Empty ? b : ingredient.BaseUomId is { } o && o != Guid.Empty ? o : null);
        }

        /// <summary>Quy đổi định lượng sang đơn vị tồn (UomConversionService); cùng đơn vị → giữ nguyên.</summary>
        public static async Task<decimal?> ToUnitAsync(IUomConversionService conversion, decimal quantity, Guid from, Guid to, DateTime on)
            => from == to ? quantity : await conversion.ConvertAsync(quantity, from, to, on);
    }
}

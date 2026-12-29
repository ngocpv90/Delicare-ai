using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHT-1 / KHT-4 / KHT-5 (D-228 – anh chốt 2026-12-26): Kế hoạch tuần. Ghép khung trên hai màn cũ (Thực đơn tuần, Đăng ký suất tuần) – chỉ gọi hàm cũ:
    /// <list type="bullet">
    /// <item>Tình trạng tuần: một hàm <see cref="BuildItem"/> dùng chung danh sách, chi tiết, Việc của tôi (D-228 a).</item>
    /// <item>Kế hoạch (bước 4) duyệt hai cấp COO → Tổng giám đốc qua engine nhiều cấp (loại <see cref="WeekPlanRules.PlanBusinessType"/>, BusinessId = Menu.Id
    /// thực đơn chung tuần). Nội dung được duyệt = món từng bữa + số suất / menu từng điểm × ngày × bữa (không có tiền – tiền ở phần đề xuất, không băm).
    /// Sửa ghi thẳng vào thực đơn / đơn (D-228 h); bản đã trình / đã duyệt giữ trong yêu cầu duyệt chỉ để so sánh.</item>
    /// <item>Doanh thu / lãi lỗ chỉ trả cho người có quyền <see cref="WeekPlanRules.MoneyScreenId"/> (D-228 l) – không chỉ ẩn trên màn.</item>
    /// </list>
    /// </summary>
    public class WeekPlanService(
        IUnitOfWork unitOfWork,
        IMenuService menuService,
        IOrderService orderService,
        IPermissionService permissionService,
        ICurrentActor currentActor,
        IClock clock,
        IOptions<BusinessRulesOptions> rules,
        IServiceProvider services) : IWeekPlanService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IMenuService _menus = menuService;
        private readonly IOrderService _orders = orderService;
        private readonly IPermissionService _permissionService = permissionService;
        private readonly ICurrentActor _currentActor = currentActor;
        private readonly IClock _clock = clock;
        private readonly BusinessRulesOptions _rules = rules.Value;
        private readonly IServiceProvider _services = services;

        // Engine duyệt dùng handler WEEK_PLAN → handler gọi lại service này: lấy engine lúc cần để không vòng phụ thuộc.
        private IApprovalRequestService Approvals => _services.GetRequiredService<IApprovalRequestService>();

        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        // ------------------------------------------------------------------ nội dung được duyệt

        public sealed class PlanSnap
        {
            /// <summary>KHT-FIX-3 (D-232 n): 2 = ảnh chụp gồm cả số gợi ý đang hiện ở bước 2; trống = bản cũ, chỉ số đã có đơn.</summary>
            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public int? V { get; set; }
            public List<SnapMenu> Menu { get; set; } = [];
            public List<SnapCell> Cells { get; set; } = [];
        }

        public sealed class SnapMenu
        {
            public int D { get; set; }
            public string M { get; set; } = "";
            /// <summary>NLC-6 (D-229 n): số lựa chọn – chỉ tuần nhiều lựa chọn (tuần cũ để trống → ảnh chụp, so sánh y như trước).</summary>
            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public int? O { get; set; }
            public string Dishes { get; set; } = "";
        }

        public sealed class SnapCell
        {
            public Guid L { get; set; }
            public string N { get; set; } = "";
            public string D { get; set; } = "";
            public string M { get; set; } = "";
            public string MN { get; set; } = "";
            public decimal Q { get; set; }
            public string S { get; set; } = "";
            /// <summary>Số gợi ý (chưa có đơn) – không ghi vào ảnh chụp: bấm đăng ký đúng số gợi ý thì không coi là thay đổi.</summary>
            [JsonIgnore]
            public bool G { get; set; }
        }

        private sealed class PlanProposal
        {
            public decimal Portions { get; set; }
            public decimal Revenue { get; set; }
            public decimal Cost { get; set; }
            public int Points { get; set; }
            public int ConfirmedPoints { get; set; }
            public string? Note { get; set; }
            public List<string> Warnings { get; set; } = [];
        }

        private async Task<PlanSnap?> SnapAsync(Menu menu)
        {
            if (menu.EffectiveFrom is not { } from)
            {
                return null;
            }
            DateTime monday = OrderService.MondayOf(from);
            var db = _unitOfWork.DbContext;
            var lines = await (from l in db.MenuLine.AsNoTracking()
                               join d in db.Dish.AsNoTracking() on l.DishId equals d.Id into dj
                               from d in dj.DefaultIfEmpty()
                               where l.MenuId == menu.Id && !l.IsDeleted
                               select new { l.DayOfWeek, l.MealType, l.SequenceNo, l.SortOrder, l.DishId, Name = d != null ? d.Name : null }).ToListAsync();
            // KHT-7: đổi món đã duyệt (MenuChangeRequest) chỉ phủ lên dòng thực đơn, không sửa MenuLine → áp vào ảnh chụp như màn Thực đơn tuần
            // (bổ sung món / đổi cả menu đã ghi thẳng vào MenuLine nên tự có).
            DateTime end = monday.AddDays(7);
            var changes = await db.MenuChangeRequest.AsNoTracking()
                .Where(r => !r.IsDeleted && r.MenuId == menu.Id && r.OrderId == null && r.MealDate >= monday && r.MealDate < end
                    && r.RequestStatus == MenuChangeStatus.Approved && r.OriginalDishId != null && r.RequestedDishId != null)
                .Select(r => new { r.OriginalDishId, r.RequestedDishId, r.MealDate, r.Reason, r.CreatedDate }).ToListAsync();
            var newIds = changes.Select(c => c.RequestedDishId!.Value).Distinct().ToList();
            var newNames = newIds.Count == 0 ? [] : await db.Dish.AsNoTracking().Where(d => newIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            string NameOf(Guid dishId, string? name, int day, string? meal, int option)
            {
                var ch = changes.Where(c => c.OriginalDishId == dishId && MenuService.MenuDayOf(c.MealDate) == day && MenuChangeScope.ParseSwap(c.Reason) == null
                        && MenuChangeScope.Matches(c.Reason, meal, option))
                    .OrderByDescending(c => c.CreatedDate).FirstOrDefault();
                return ch != null ? newNames.GetValueOrDefault(ch.RequestedDishId!.Value) ?? name ?? "?" : name ?? "?";
            }
            // NLC-6 (D-229 n): tuần nhiều lựa chọn chụp theo từng lựa chọn → bảng so sánh nêu rõ "Menu phụ 2, Trưa T4".
            bool lc = MenuService.IsLc(menu);
            var snap = new PlanSnap
            {
                V = 2,
                Menu = lines.GroupBy(l => new { l.DayOfWeek, M = l.MealType ?? "", O = lc ? l.SequenceNo ?? 1 : (int?)null })
                    .Select(g => new SnapMenu
                    {
                        D = g.Key.DayOfWeek ?? 0, M = g.Key.M, O = g.Key.O,
                        Dishes = string.Join(" · ", g.OrderBy(x => x.SortOrder).ThenBy(x => x.DishId).Select(x => NameOf(x.DishId, x.Name, g.Key.DayOfWeek ?? 0, g.Key.M, x.SequenceNo ?? 1))),
                    })
                    .OrderBy(x => x.D).ThenBy(x => x.M, StringComparer.Ordinal).ThenBy(x => x.O).ToList(),
            };
            var overview = (await _orders.GetWeekOverview(new OrderWeekOverviewRequest { WeekStart = monday })).Data;
            foreach (var c in overview?.ListCustomer ?? [])
            {
                foreach (var p in c.ListPoint)
                {
                    foreach (var row in p.ListMealRow)
                    {
                        foreach (var cell in row.ListCell)
                        {
                            bool out0 = p.ListCell.FirstOrDefault(x => x.Date == cell.Date)?.Status == OrderService.CellNoContract;
                            decimal q = out0 ? 0 : cell.Quantity ?? cell.Forecast ?? 0;
                            string sets = string.Join("; ", cell.ListSet.Where(s => s.Quantity != 0).OrderBy(s => s.Name, StringComparer.Ordinal)
                                .Select(s => $"{s.Name}={s.Quantity.ToString("0.##", CultureInfo.InvariantCulture)}"));
                            if (q == 0 && sets.Length == 0)
                            {
                                continue;
                            }
                            snap.Cells.Add(new SnapCell
                            {
                                L = p.DeliveryLocationId, N = $"{c.CustomerName} › {p.LocationName}", D = cell.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                                M = row.MealType ?? "", MN = row.MealName ?? row.MealType ?? "", Q = q, S = sets, G = cell.Quantity == null,
                            });
                        }
                    }
                }
            }
            snap.Cells = snap.Cells.OrderBy(x => x.L).ThenBy(x => x.D, StringComparer.Ordinal).ThenBy(x => x.M, StringComparer.Ordinal).ToList();
            return snap;
        }

        /// <summary>YCD-4 [w3], [w4a]: yêu cầu đổi định lượng (chờ / đã duyệt) của tuần, gộp theo trạng thái × bữa × món × định lượng.</summary>
        private async Task<(List<WeekPlanPortionModel> Lines, List<string> Gone)> PortionLinesAsync(DateTime monday)
        {
            var db = _unitOfWork.DbContext;
            var all = await db.MealSpecialRequest.AsNoTracking()
                .Where(r => !r.IsDeleted && r.WeekStart == monday && r.RequestType == MealSpecialRequestType.Portion && r.DishId != null
                    && (r.Status == MealSpecialRequestStatus.Pending || r.Status == MealSpecialRequestStatus.Approved))
                .Select(r => new { r.Status, r.MealType, r.DishId, r.StandardSize, r.RequestedSize, r.UnitId, r.Portions, r.CustomerId, r.DeliveryLocationId, r.MealDate }).ToListAsync();
            if (all.Count == 0)
            {
                return ([], []);
            }
            // KHT-ALL U26 (quyết định tự chọn 46, D-230 / DLM-5): món của yêu cầu không còn trong bữa của điểm (đổi món sau công bố) → yêu cầu không áp:
            // bỏ khỏi khối "Định lượng khác chuẩn", nêu ở Cần chú ý – cùng phép kiểm với SpecialPortions (MRP, sản xuất) và MealSpecialRequestService.Gone.
            var present = new HashSet<(DateTime, Guid, Guid?, string, Guid)>();
            var served = new HashSet<(DateTime, Guid, Guid?, string)>();
            foreach (DateTime day in all.Select(r => r.MealDate.Date).Distinct())
            {
                var (demands, orders, _, _) = await ProductionRules.DishDemandsAsync(db, day, PortionOrderStatuses, _rules);
                var ownerOf = SpecialPortions.OwnerOf(orders);
                foreach (var d in demands)
                {
                    if (ownerOf(d.OrderId) is { } o)
                    {
                        present.Add((day, o.CustomerId, o.LocationId, (d.MealType ?? string.Empty).Trim().ToUpperInvariant(), d.DishId));
                        served.Add((day, o.CustomerId, o.LocationId, (d.MealType ?? string.Empty).Trim().ToUpperInvariant()));
                    }
                }
            }
            // Điểm chưa có đơn cho bữa đó → chưa kết luận được (giữ yêu cầu); có đơn mà không còn món → yêu cầu không áp.
            bool Here(Guid customer, Guid? location, DateTime date, string? meal, Guid dish)
            {
                string m = (meal ?? string.Empty).Trim().ToUpperInvariant();
                return !served.Contains((date.Date, customer, location, m)) || present.Contains((date.Date, customer, location, m, dish));
            }
            var rows = all.Where(r => Here(r.CustomerId, r.DeliveryLocationId, r.MealDate, r.MealType, r.DishId!.Value)).ToList();
            var goneRows = all.Where(r => r.Status == MealSpecialRequestStatus.Approved && !Here(r.CustomerId, r.DeliveryLocationId, r.MealDate, r.MealType, r.DishId!.Value)).ToList();
            var gone = new List<string>();
            if (goneRows.Count != 0)
            {
                var gc = goneRows.Select(r => r.CustomerId).Distinct().ToList();
                var gd = goneRows.Select(r => r.DishId!.Value).Distinct().ToList();
                var cn = await db.Customer.AsNoTracking().Where(c => gc.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name ?? c.Code);
                var dn = await db.Dish.AsNoTracking().Where(d => gd.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name ?? d.Code);
                gone.AddRange(goneRows.Select(r => string.Format(ConstantHelper.Message.SpecialPortionDishGone, cn.GetValueOrDefault(r.CustomerId), dn.GetValueOrDefault(r.DishId!.Value),
                    MenuService.MealName(r.MealType).ToLowerInvariant(), r.MealDate.ToString("dd/MM", CultureInfo.InvariantCulture))).Distinct());
            }
            if (rows.Count == 0)
            {
                return ([], gone);
            }
            // KHT-ALL U12: yêu cầu cả bữa của điểm (Portions trống) = số suất đơn của điểm, ngày, bữa đó – không phải 0.
            var whole = rows.Where(r => r.Portions == null).ToList();
            var dates = whole.Select(r => r.MealDate.Date).Distinct().ToList();
            var meals = whole.Count == 0 ? [] : await (from o in db.Order.AsNoTracking()
                                                        join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                                        where !o.IsDeleted && !l.IsDeleted && o.Status != OrderStatus.Cancelled && dates.Contains(o.MealDate) && l.MealType != null
                                                        select new { o.CustomerId, o.DeliveryLocationId, o.MealDate, l.MealType, l.Quantity }).ToListAsync();
            decimal MealsOf(Guid customer, Guid? location, DateTime date, string? meal, decimal? portions)
            {
                decimal all = meals.Where(m => m.CustomerId == customer && m.DeliveryLocationId == location && m.MealDate.Date == date.Date && string.Equals(m.MealType, meal, StringComparison.OrdinalIgnoreCase)).Sum(m => m.Quantity);
                return portions is { } p ? p : all;
            }
            var dishIds = rows.Select(r => r.DishId!.Value).Distinct().ToList();
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            var units = await DishPortionRules.LoadUnitsAsync(db);
            var unitIds = rows.Where(r => r.UnitId != null).Select(r => r.UnitId!.Value).Distinct().ToList();
            var unitNames = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            string Unit(Guid? id) => units.IsCount(id) && id is { } u ? unitNames.GetValueOrDefault(u) ?? "cái" : "g";
            return ([.. rows.GroupBy(r => new { r.Status, r.MealType, Dish = r.DishId!.Value, r.StandardSize, r.RequestedSize, r.UnitId })
                .Select(g => new WeekPlanPortionModel
                {
                    Status = g.Key.Status, MealType = g.Key.MealType, MealName = MenuService.MealName(g.Key.MealType), DishId = g.Key.Dish,
                    DishName = dishes.GetValueOrDefault(g.Key.Dish),
                    StandardText = g.Key.StandardSize is { } s ? DishPortionRules.Text(s, Unit(g.Key.UnitId)) : "chuẩn",
                    SizeText = g.Key.RequestedSize is { } z ? DishPortionRules.Text(z, Unit(g.Key.UnitId)) : null,
                    Portions = g.Sum(r => MealsOf(r.CustomerId, r.DeliveryLocationId, r.MealDate, r.MealType, r.Portions)), Customers = g.Select(r => r.CustomerId).Distinct().Count(),
                })
                .OrderBy(p => p.MealType).ThenBy(p => p.DishName)], gone);
        }

        /// <summary>Đơn dùng để kiểm món của yêu cầu còn trong bữa – cùng tập với MealSpecialRequestService.</summary>
        private static readonly string[] PortionOrderStatuses = [OrderStatus.Draft, OrderStatus.Submitted, OrderStatus.Confirmed, OrderStatus.Locked, OrderStatus.InProduction, OrderStatus.Delivered, OrderStatus.Reconciled];

        /// <summary>
        /// YCD-4 (D-230 q): ô đổi menu theo yêu cầu đặc biệt đã được Tổng giám đốc duyệt riêng → không tính là thay đổi so với kế hoạch đã duyệt
        /// (không bắt Kinh doanh trình lại, không chuyển "Đang điều chỉnh"). Khi so, ô đó lấy lại phần chia menu của bản đã duyệt; tổng suất vẫn so như thường.
        /// </summary>
        private async Task<PlanSnap?> ExcuseSpecialAsync(PlanSnap? old, PlanSnap? now, DateTime monday)
        {
            if (old == null || now == null)
            {
                return now;
            }
            var keys = (await _unitOfWork.DbContext.MealSpecialRequest.AsNoTracking()
                    .Where(r => !r.IsDeleted && r.WeekStart == monday && r.RequestType == MealSpecialRequestType.Menu && r.Status == MealSpecialRequestStatus.Approved && r.DeliveryLocationId != null)
                    .Select(r => new { L = r.DeliveryLocationId!.Value, r.MealDate, r.MealType }).ToListAsync())
                .Select(r => (r.L, r.MealDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), (r.MealType ?? "").Trim().ToUpperInvariant())).ToHashSet();
            if (keys.Count == 0)
            {
                return now;
            }
            var before = old.Cells.GroupBy(c => (c.L, c.D, c.M.ToUpperInvariant())).ToDictionary(g => g.Key, g => g.First());
            foreach (var c in now.Cells.Where(c => keys.Contains((c.L, c.D, c.M.ToUpperInvariant()))))
            {
                c.S = before.TryGetValue((c.L, c.D, c.M.ToUpperInvariant()), out var b) ? b.S : "";
            }
            return now;
        }

        public async Task<string?> BuildPlanStateAsync(Guid menuId)
        {
            var menu = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId && !m.IsDeleted);
            return menu == null ? null : JsonConvert.SerializeObject(await SnapAsync(menu));
        }

        public async Task<string?> DescribePlanAsync(Guid menuId)
        {
            var menu = await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId);
            if (menu?.EffectiveFrom is not { } from)
            {
                return menu?.Code;
            }
            DateTime monday = OrderService.MondayOf(from);
            return $"Kế hoạch tuần {monday:dd/MM} – {monday.AddDays(6):dd/MM}";
        }

        private static PlanSnap? ParseSnap(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }
            try
            {
                return JsonConvert.DeserializeObject<PlanSnap>(json);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static readonly string[] DayNames = ["Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy", "Chủ nhật"];

        private static string DayName(int d) => d >= 1 && d <= 7 ? DayNames[d - 1] : d == 0 ? "Chủ nhật" : d.ToString(CultureInfo.InvariantCulture);

        /// <summary>T2 … T7, CN (D-229 n: "Menu phụ 2, Trưa T4").</summary>
        private static string DayShort(int d) => d >= 1 && d <= 6 ? "T" + (d + 1).ToString(CultureInfo.InvariantCulture) : "CN";

        private static string Cap(string s) => s.Length == 0 ? s : s[..1] + s[1..].ToLowerInvariant();

        /// <summary>D-228 (f): bảng khác biệt giữa bản đã trình / đã duyệt và hiện tại – Thực đơn, Số suất, Menu của khách.</summary>
        public static List<WeekPlanDiffModel> Diff(PlanSnap? before, PlanSnap? after)
        {
            var list = new List<WeekPlanDiffModel>();
            if (before == null || after == null)
            {
                return list;
            }
            // Bản trình trước KHT-FIX-3 không chụp số gợi ý → không coi số gợi ý là thay đổi.
            var afterCells = before.V == null ? after.Cells.Where(c => !c.G).ToList() : after.Cells;
            var bm = before.Menu.ToDictionary(x => (x.D, x.M, x.O));
            var am = after.Menu.ToDictionary(x => (x.D, x.M, x.O));
            foreach (var k in bm.Keys.Union(am.Keys).OrderBy(k => k.D).ThenBy(k => k.M, StringComparer.Ordinal).ThenBy(k => k.O))
            {
                string? b = bm.GetValueOrDefault(k)?.Dishes, a = am.GetValueOrDefault(k)?.Dishes;
                if (!string.Equals(b, a, StringComparison.Ordinal))
                {
                    string where = k.O is int o
                        ? $"{MenuService.OptionName(k.M, o)}, {Cap(MenuService.MealLabel(k.M))} {DayShort(k.D)}"
                        : $"{DayName(k.D)} · Bữa {MenuService.MealLabel(k.M).ToLowerInvariant()}";
                    list.Add(new WeekPlanDiffModel { Kind = "Thực đơn", Where = where, Before = b ?? "—", After = a ?? "—" });
                }
            }
            var bc = before.Cells.GroupBy(x => (x.L, x.D, x.M)).ToDictionary(g => g.Key, g => g.First());
            var ac = afterCells.GroupBy(x => (x.L, x.D, x.M)).ToDictionary(g => g.Key, g => g.First());
            foreach (var k in bc.Keys.Union(ac.Keys).OrderBy(k => k.D, StringComparer.Ordinal).ThenBy(k => k.M, StringComparer.Ordinal))
            {
                var b = bc.GetValueOrDefault(k);
                var a = ac.GetValueOrDefault(k);
                var any = a ?? b!;
                string where = $"{any.N} · {DateTime.ParseExact(k.D, "yyyy-MM-dd", CultureInfo.InvariantCulture):dd/MM} · {any.MN}";
                decimal bq = b?.Q ?? 0, aq = a?.Q ?? 0;
                if (bq != aq)
                {
                    list.Add(new WeekPlanDiffModel { Kind = "Số suất", Where = where, Before = bq.ToString("#,0.##", Vi), After = aq.ToString("#,0.##", Vi) });
                }
                if (!string.Equals(b?.S ?? "", a?.S ?? "", StringComparison.Ordinal))
                {
                    list.Add(new WeekPlanDiffModel { Kind = "Menu của khách", Where = where, Before = string.IsNullOrEmpty(b?.S) ? "—" : b!.S, After = string.IsNullOrEmpty(a?.S) ? "—" : a!.S });
                }
            }
            return list;
        }

        // ------------------------------------------------------------------ tình trạng tuần (một hàm dùng chung)

        /// <summary>Dữ liệu thô của một tuần đọc từ hai màn cũ + engine duyệt.</summary>
        public sealed class WeekFacts
        {
            public DateTime Monday { get; init; }
            public DateTime Today { get; init; }
            public DateTime Now { get; init; }
            public DateTime? LockAt { get; init; }
            public MenuWeekListItemModel? Menu { get; init; }
            public int? MenuStep { get; init; }
            public bool MenuPublished { get; init; }
            /// <summary>Kế hoạch tuần đang bật (tuần chạy trước khi bật thì không đòi duyệt).</summary>
            public bool Enabled { get; init; } = true;
            public OrderWeekListItemModel? Order { get; set; } // KHT-FIX-1.4 (a): danh sách nạp phần thực đơn / duyệt trước (song song), gắn đơn hàng sau
            public ApprovalRequest? PlanOpen { get; init; }
            public ApprovalRequest? PlanApproved { get; init; }
            public ApprovalRequest? PlanLastClosed { get; init; }
            public int ChangedSinceApproved { get; init; }

            /// <summary>Danh sách thay đổi so với bản đã duyệt – cùng phép so với <see cref="ChangedSinceApproved"/> (bước 4 hiện đúng danh sách này).</summary>
            public List<WeekPlanDiffModel>? DiffSinceApproved { get; init; }
            public bool CanMenuEdit { get; init; }
            public bool CanSalesEdit { get; init; }
            public bool CanMenuDecide { get; init; }
            public bool CanPlanDecide { get; init; }
        }

        /// <summary>
        /// KHT-1 (D-228 a): tình trạng, bước, việc tiếp theo (ai / làm gì / hạn), nút theo vai trò. Hàm thuần (không đọc DB) – test được.
        /// </summary>
        public static WeekPlanItemModel BuildItem(WeekFacts f)
        {
            DateTime current = OrderService.MondayOf(f.Today);
            DateTime lockAt = f.LockAt ?? f.Monday.AddDays(-3).AddHours(20);
            var it = new WeekPlanItemModel
            {
                WeekStart = f.Monday, WeekNo = ISOWeek.GetWeekOfYear(f.Monday),
                WeekTag = f.Monday == current ? "Tuần này" : f.Monday == current.AddDays(7) ? "Tuần sau" : null,
                IsPast = f.Monday.AddDays(6) < f.Today,
                MenuId = f.Menu?.MenuId is { } mid && mid != Guid.Empty ? mid : null, MenuCode = f.Menu?.MenuCode,
                MenuState = f.Menu?.WeekState ?? "NONE", MenuStateName = f.Menu?.WeekStateName ?? "Chưa lập", MenuApprovalStep = f.MenuStep,
                EmptyCells = f.Menu == null ? 0 : Math.Max(0, f.Menu.TotalCells - f.Menu.FilledCells),
                Points = f.Order?.PointCount ?? 0, ConfirmedPoints = f.Order?.ConfirmedPoints ?? 0, UnsentPoints = f.Order?.UnsentPoints ?? 0,
                Portions = f.Order?.ShownTotal ?? 0,
                PlanRequestId = f.PlanOpen?.Id, PlanRequestNo = f.PlanOpen?.RequestNo, PlanApprovalStep = f.PlanOpen?.CurrentStepNo,
                WeekLockAt = lockAt, AfterCutoff = f.Now >= lockAt,
            };
            int openPoints = Math.Max(0, it.Points - it.ConfirmedPoints);
            string menuMaker = "Kinh doanh / Bếp trưởng";
            if (it.IsPast)
            {
                Set(it, "PAST", "Đã qua", "past", 4, null, null, null);
            }
            else if (!f.MenuPublished)
            {
                string ms = it.MenuState;
                if (ms == "SUBMITTED" || ms == "APPROVED")
                {
                    bool ceo = (f.MenuStep ?? 1) >= 2;
                    Set(it, "MENU_WAIT", ceo ? "Chờ Tổng giám đốc duyệt thực đơn" : "Chờ COO duyệt thực đơn", "cho", 1,
                        ceo ? "Tổng giám đốc" : "COO", ceo ? "Tổng giám đốc duyệt công bố thực đơn" : "COO duyệt thực đơn", WeekPlanRules.MenuDueAt(f.Monday));
                    it.NextDueAllDay = true;
                }
                else
                {
                    Set(it, ms == "RETURNED" ? "MENU_BACK" : "MENU_DRAFT", ms == "RETURNED" ? "Thực đơn bị trả lại" : "Đang lập thực đơn", "lap", 1, menuMaker,
                        it.EmptyCells > 0 ? $"Chọn món cho {it.EmptyCells} bữa còn trống, rồi trình duyệt" : ms == "RETURNED" ? "Sửa theo góp ý rồi trình duyệt lại" : "Trình duyệt thực đơn",
                        WeekPlanRules.MenuDueAt(f.Monday));
                    it.NextDueAllDay = true;
                }
                // D-232 (o): tuần đã chạy mà thực đơn còn chưa công bố thì kế hoạch cũng chưa duyệt → cùng ghi đỏ; việc tiếp theo vẫn là việc duyệt thực đơn.
                if (f.Enabled && f.Monday <= f.Today)
                {
                    it.RunUnapproved = true;
                    it.StateName = "Đang chạy, chưa duyệt kế hoạch";
                }
            }
            else if (f.Monday <= f.Today)
            {
                // D-232 (o): tuần đã chạy mà bản kế hoạch gần nhất chưa được duyệt.
                it.RunUnapproved = f.Enabled && !(f.PlanApproved != null && (f.PlanLastClosed == null || f.PlanLastClosed.Id == f.PlanApproved.Id || f.PlanLastClosed.CompletedAt <= f.PlanApproved.CompletedAt));
                Set(it, "RUN", it.RunUnapproved ? "Đang chạy, chưa duyệt kế hoạch" : "Đang chạy", "run", 4, null, null, null);
            }
            else if (f.PlanOpen != null)
            {
                bool ceo = (f.PlanOpen.CurrentStepNo ?? 1) >= 2;
                Set(it, "PLAN_WAIT", ceo ? "Chờ Tổng giám đốc duyệt kế hoạch" : "Chờ COO duyệt kế hoạch", "cho", 4,
                    ceo ? "Tổng giám đốc" : "COO", ceo ? "Tổng giám đốc duyệt kế hoạch" : "COO duyệt kế hoạch", lockAt);
            }
            else if (f.PlanApproved != null && (f.PlanLastClosed == null || f.PlanLastClosed.Id == f.PlanApproved.Id || f.PlanLastClosed.CompletedAt <= f.PlanApproved.CompletedAt))
            {
                if (f.ChangedSinceApproved > 0 && !it.AfterCutoff)
                {
                    Set(it, "PLAN_ADJ", "Đang điều chỉnh", "lap", 4, "Kinh doanh", $"Trình duyệt lại kế hoạch ({f.ChangedSinceApproved} thay đổi)", lockAt);
                }
                else
                {
                    Set(it, "PLAN_OK", "Đã duyệt", "ok", 4, null, null, null);
                }
            }
            else if (f.PlanLastClosed?.RequestStatus == ApprovalRequestService.Rejected)
            {
                Set(it, "PLAN_BACK", "Kế hoạch bị trả lại", "lap", 4, "Kinh doanh", "Sửa theo góp ý rồi trình duyệt lại", lockAt);
            }
            else if (openPoints > 0 && !it.AfterCutoff)
            {
                Set(it, "PORTION", "Đang nhập suất", "lap", 2, "Kinh doanh", $"Chốt suất với {openPoints} điểm giao còn lại", lockAt);
            }
            else
            {
                Set(it, "PLAN_DRAFT", it.AfterCutoff ? "Chưa duyệt kế hoạch – đã qua mốc chốt" : "Chờ trình kế hoạch", "lap", 4, "Kinh doanh", "Kinh doanh trình duyệt kế hoạch", lockAt);
            }
            it.Overdue = it.NextDue != null && f.Now > it.NextDue;

            // Nút theo vai trò: Duyệt (người đang giữ cấp duyệt) > Làm tiếp (người làm bước) > Xem.
            if (it.State == "MENU_WAIT" && f.CanMenuDecide)
            {
                (it.Action, it.ActionStep) = ("APPROVE", 1);
            }
            else if (it.State == "PLAN_WAIT" && f.CanPlanDecide)
            {
                (it.Action, it.ActionStep) = ("APPROVE", 4);
            }
            else if (it.Step == 1 && it.State != "MENU_WAIT" && f.CanMenuEdit)
            {
                (it.Action, it.ActionStep) = ("DO", 1);
            }
            else if (it.Step >= 2 && it.Tab == "lap" && f.CanSalesEdit)
            {
                (it.Action, it.ActionStep) = ("DO", it.Step);
            }
            else
            {
                (it.Action, it.ActionStep) = ("VIEW", f.CanSalesEdit && it.Step >= 2 ? it.Step : f.CanMenuEdit || f.CanMenuDecide ? 1 : it.Step);
            }
            return it;
        }

        private static void Set(WeekPlanItemModel it, string state, string name, string tab, int step, string? who, string? what, DateTime? due)
        {
            (it.State, it.StateName, it.Tab, it.Step, it.NextWho, it.NextWhat, it.NextDue) = (state, name, tab, step, who, what, due);
        }

        private sealed class Ctx
        {
            public UserPermissions? Perms { get; init; }
            public Guid? Me { get; init; }
            public bool Money { get; init; }
            public bool MenuEdit { get; init; }
            public bool SalesEdit { get; init; }
        }

        private async Task<Ctx> CtxAsync()
        {
            var me = _currentActor.Actor;
            var perms = me == null ? null : await _permissionService.GetAsync(me.UserId);
            bool Allowed(string screen, PermissionAction a) => perms != null && _permissionService.IsAllowed(perms, screen, a);
            return new Ctx
            {
                Perms = perms, Me = me?.UserId,
                Money = me?.Type == ActorType.System || Allowed(WeekPlanRules.MoneyScreenId, PermissionAction.View),
                MenuEdit = Allowed("menu-menu", PermissionAction.Edit),
                SalesEdit = Allowed("crm-order-week", PermissionAction.Edit),
            };
        }

        /// <param name="preload">KHT-FIX-1.4 (a): danh sách tuần nạp sẵn yêu cầu duyệt của mọi thực đơn bằng MỘT truy vấn (trước: 1 truy vấn / tuần).</param>
        private async Task<WeekFacts> FactsAsync(DateTime monday, MenuWeekListItemModel? menuItem, OrderWeekListItemModel? orderItem, Ctx ctx, Menu? menu, bool withDiff,
            ILookup<Guid, ApprovalRequest>? preload = null)
        {
            var db = _unitOfWork.DbContext;
            ApprovalRequest? menuOpen = null, planOpen = null, planApproved = null, planLast = null;
            int changed = 0;
            List<WeekPlanDiffModel>? diff = null;
            bool canMenuDecide = false, canPlanDecide = false;
            if (menu != null)
            {
                var reqs = preload != null ? preload[menu.Id].OrderByDescending(a => a.RequestedAt).ToList() : await db.ApprovalRequest.AsNoTracking()
                    .Where(a => !a.IsDeleted && a.BusinessId == menu.Id && (a.BusinessType == WeekPlanRules.MenuBusinessType || a.BusinessType == WeekPlanRules.PlanBusinessType))
                    .OrderByDescending(a => a.RequestedAt).ToListAsync();
                menuOpen = reqs.FirstOrDefault(a => a.BusinessType == WeekPlanRules.MenuBusinessType && ApprovalRequestService.OpenStatuses.Contains(a.RequestStatus));
                var plans = reqs.Where(a => a.BusinessType == WeekPlanRules.PlanBusinessType).ToList();
                planOpen = plans.FirstOrDefault(a => ApprovalRequestService.OpenStatuses.Contains(a.RequestStatus));
                planApproved = plans.Where(a => a.RequestStatus == ApprovalRequestService.Approved).OrderByDescending(a => a.CompletedAt).FirstOrDefault();
                planLast = plans.Where(a => !ApprovalRequestService.OpenStatuses.Contains(a.RequestStatus) && a.RequestStatus != ApprovalRequestService.Cancelled)
                    .OrderByDescending(a => a.CompletedAt ?? a.RequestedAt).FirstOrDefault();
                if (ctx.Me != null && menuOpen != null)
                {
                    canMenuDecide = (await Approvals.CanDecideAsync(WeekPlanRules.MenuBusinessType, menu.Id)).Can;
                }
                if (ctx.Me != null && planOpen != null)
                {
                    canPlanDecide = (await Approvals.CanDecideAsync(WeekPlanRules.PlanBusinessType, menu.Id)).Can;
                }
                if (withDiff && planOpen == null && planApproved != null && monday.AddDays(6) >= _clock.Today)
                {
                    var old = ParseSnap(ApprovalRequestService.UnwrapPayload(planApproved.PayloadJson).State);
                    diff = Diff(old, await ExcuseSpecialAsync(old, await SnapAsync(menu), monday));
                    changed = diff.Count;
                }
            }
            return new WeekFacts
            {
                Monday = monday, Today = _clock.Today, Now = _clock.Now, LockAt = _orders.WeekLockOf(monday),
                Menu = menuItem, MenuStep = menuOpen?.CurrentStepNo, MenuPublished = WeekPlanRules.Published(menu), Enabled = WeekPlanRules.On(_rules),
                Order = orderItem, PlanOpen = planOpen, PlanApproved = planApproved, PlanLastClosed = planLast, ChangedSinceApproved = changed, DiffSinceApproved = diff,
                CanMenuEdit = ctx.MenuEdit, CanSalesEdit = ctx.SalesEdit, CanMenuDecide = canMenuDecide, CanPlanDecide = canPlanDecide,
            };
        }

        /// <summary>KHT-FIX-3 (D-232 n): tiền của tuần lấy từ bảng số dùng chung (đúng suất đang hiện ở bước 2). Không quyền tiền (D-228 l) hoặc thực đơn chưa công bố (D-228 f) → không trả tiền.</summary>
        private static void FillMoney(WeekPlanItemModel it, WeekBoardModel? board, bool money, bool published)
        {
            if (board == null)
            {
                return;
            }
            (it.NoDish, it.MissingCost) = (board.NoDish, board.MissingCost);
            if (money && published)
            {
                (it.Revenue, it.Cost, it.FcPct, it.Profit) = (board.Revenue, board.Cost, board.FcPct, board.Profit);
            }
        }

        // ------------------------------------------------------------------ danh sách / chi tiết

        /// <summary>
        /// KHT-GO-3 (D-228 v): xuất danh sách Kế hoạch tuần (.xlsx) – cùng số với màn (GetList) + "Đã phục vụ" theo biên bản giao (Order/GetWeeks, có lọc Kinh doanh phụ trách).
        /// Lọc người phụ trách → suất / điểm / đã phục vụ là của khách người đó; cột tiền chỉ khi có quyền xem tiền (D-228 l) và không lọc người phụ trách.
        /// </summary>
        public async Task<IResult<byte[]>> ExportList(WeekPlanListRequest request, Guid? ownerId)
        {
            try
            {
                var list = (await GetList(request)).Data;
                if (list == null)
                {
                    return Result<byte[]>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var orders = (await _orders.GetWeeks(new OrderWeekListRequest { PageSize = 500, OwnerId = ownerId, Year = request.Year })).Data?.ListData ?? [];
                var byWeek = orders.GroupBy(o => o.WeekStart.Date).ToDictionary(g => g.Key, g => g.First());
                var rows = list.ListData.Where(r => request.Year == null || r.WeekStart.Year == request.Year || r.WeekStart.AddDays(6).Year == request.Year)
                    .Where(r => ownerId == null || byWeek.ContainsKey(r.WeekStart.Date)).OrderByDescending(r => r.WeekStart).ToList();
                bool money = list.CanSeeMoney && ownerId == null;
                using var wb = new ClosedXML.Excel.XLWorkbook();
                var ws = wb.Worksheets.Add("Ke hoach tuan");
                var head = new List<string> { "Tuần", "Từ ngày", "Đến ngày", "Tình trạng", "Việc tiếp theo", "Suất", "Điểm giao", "Điểm đã chốt", "Đã phục vụ", "Chênh lệch" };
                if (money)
                {
                    head.AddRange(["Doanh thu", "FC (%)", "Lãi sau nguyên liệu"]);
                }
                for (int i = 0; i < head.Count; i++)
                {
                    ws.Cell(1, i + 1).Value = head[i];
                }
                ws.Range(1, 1, 1, head.Count).Style.Font.SetBold().Font.SetFontColor(ClosedXML.Excel.XLColor.White).Fill.SetBackgroundColor(ClosedXML.Excel.XLColor.FromHtml("#91AF42"));
                int r = 2;
                foreach (var w in rows)
                {
                    var o = byWeek.GetValueOrDefault(w.WeekStart.Date);
                    decimal portions = ownerId == null ? w.Portions : o?.ShownTotal ?? 0;
                    ws.Cell(r, 1).Value = $"Tuần {w.WeekNo}";
                    ws.Cell(r, 2).Value = w.WeekStart.Date; ws.Cell(r, 2).Style.DateFormat.Format = "dd/MM/yyyy";
                    ws.Cell(r, 3).Value = w.WeekStart.Date.AddDays(6); ws.Cell(r, 3).Style.DateFormat.Format = "dd/MM/yyyy";
                    ws.Cell(r, 4).Value = w.StateName ?? string.Empty;
                    ws.Cell(r, 5).Value = string.Join(" ", new[] { w.NextWho, w.NextWhat }.Where(s => !string.IsNullOrWhiteSpace(s)));
                    ws.Cell(r, 6).Value = portions;
                    ws.Cell(r, 7).Value = ownerId == null ? w.Points : o?.PointCount ?? 0;
                    ws.Cell(r, 8).Value = ownerId == null ? w.ConfirmedPoints : o?.ConfirmedPoints ?? 0;
                    if (o?.DeliveredTotal is { } dv)
                    {
                        ws.Cell(r, 9).Value = dv;
                        ws.Cell(r, 10).Value = dv - portions;
                    }
                    if (money)
                    {
                        if (w.Revenue is { } rev) ws.Cell(r, 11).Value = rev;
                        if (w.FcPct is { } fc) ws.Cell(r, 12).Value = fc;
                        if (w.Profit is { } pf) ws.Cell(r, 13).Value = pf;
                    }
                    r++;
                }
                ws.Range(2, 6, Math.Max(2, r - 1), head.Count).Style.NumberFormat.Format = "#,##0";
                ws.Columns().AdjustToContents();
                using var stream = new MemoryStream();
                wb.SaveAs(stream);
                return Result<byte[]>.Success(stream.ToArray(), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportList: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<WeekPlanListModel>> GetList(WeekPlanListRequest request)
        {
            try
            {
                var ctx = await CtxAsync();
                DateTime today = _clock.Today, current = OrderService.MondayOf(today);
                // KHT-FIX-1.4 (a): danh sách Thực đơn tuần và Đăng ký suất tuần (hai hàm cũ, không sửa) chạy SONG SONG – thực đơn ở scope DI riêng (DbContext riêng,
                // cùng người dùng qua HttpContext), đơn hàng ở scope của yêu cầu. Kết quả giữ nguyên như gọi lần lượt.
                // Tốc độ (QĐ14): số suất / điểm giao / tiền chỉ tính cho tuần từ 4 tuần trước tới 8 tuần tới; tuần cũ hơn tính đủ khi mở tab Đã qua, tuần xa hơn tính khi mở tuần –
                // dòng tuần cũ vẫn có trong danh sách (lấy ngày có đơn, không tính số).
                bool past = string.Equals(request.Tab, "past", StringComparison.OrdinalIgnoreCase), full = request.Year != null || past;
                DateTime near = current.AddDays(-28), far = current.AddDays(56);
                bool MoneyWeek(DateTime monday) => (monday.AddDays(6) >= today || monday >= near) && (full || monday <= far);
                // Hai nhánh chạy cùng lúc với danh sách Đăng ký suất tuần (scope của yêu cầu, kèm tiền từng tuần – D-232 n): (A) danh sách Thực đơn tuần + thực đơn;
                // (B) sau A: yêu cầu duyệt, quyền duyệt, khác biệt so với bản đã duyệt của từng thực đơn. Mỗi nhánh một scope DI (DbContext riêng, cùng người dùng qua HttpContext).
                using var scopeA = _services.CreateScope();
                using var scopeB = _services.CreateScope();
                var weeksTask = WeeksAsync(scopeA.ServiceProvider);
                var factsTask = PrefetchAsync(scopeB.ServiceProvider);
                async Task<(List<MenuWeekListItemModel> Weeks, Dictionary<Guid, Menu> Menus)> WeeksAsync(IServiceProvider sp)
                {
                    var weeks = (await sp.GetRequiredService<IMenuService>().GetWeeks(new MenuWeekListRequest { Year = request.Year, Tab = "all", PageSize = 500 })).Data?.ListData ?? [];
                    var ids = weeks.Where(m => m.MenuId != Guid.Empty).Select(m => m.MenuId).ToList();
                    return (weeks, await sp.GetRequiredService<IUnitOfWork>().DbContext.Menu.AsNoTracking().Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id));
                }
                // Người không có quyền tiền → không cần tính tiền từng tuần.
                Func<DateTime, bool> boardFor = m => ctx.Money && MoneyWeek(m);
                async Task<Dictionary<DateTime, WeekFacts>> PrefetchAsync(IServiceProvider sp)
                {
                    var (weeks, menus) = await weeksTask;
                    var wp = (WeekPlanService)sp.GetRequiredService<IWeekPlanService>();
                    var ids = menus.Keys.ToList();
                    var reqAll = (await sp.GetRequiredService<IUnitOfWork>().DbContext.ApprovalRequest.AsNoTracking()
                        .Where(a => !a.IsDeleted && a.BusinessId != null && ids.Contains(a.BusinessId.Value) && (a.BusinessType == WeekPlanRules.MenuBusinessType || a.BusinessType == WeekPlanRules.PlanBusinessType))
                        .ToListAsync()).ToLookup(a => a.BusinessId!.Value);
                    var facts = new Dictionary<DateTime, WeekFacts>();
                    foreach (var mi in weeks)
                    {
                        DateTime monday = mi.WeekStart.Date;
                        if (!facts.ContainsKey(monday) && menus.GetValueOrDefault(mi.MenuId) is { } menu)
                        {
                            facts[monday] = await wp.FactsAsync(monday, mi, null, ctx, menu, monday.AddDays(6) >= today, reqAll);
                        }
                    }
                    return facts;
                }
                // Cửa sổ thường (không lọc năm / Đã qua): chia hai nửa [near, tuần này] ‖ [tuần sau, far] – nửa sau ở scope riêng. Mỗi tuần do hàm cũ tính độc lập
                // (kể cả tuần trước để so %), nên hợp hai nửa = một lần gọi cả cửa sổ.
                using var scopeC = _services.CreateScope();
                var laterTask = full ? Task.FromResult<List<OrderWeekListItemModel>>([])
                    : LaterAsync(scopeC.ServiceProvider);
                async Task<List<OrderWeekListItemModel>> LaterAsync(IServiceProvider sp)
                    => (await sp.GetRequiredService<IOrderService>().GetWeeks(new OrderWeekListRequest { Tab = "all", PageSize = 500, FromWeek = current.AddDays(7), ToWeek = far }, boardFor)).Data?.ListData ?? [];
                List<OrderWeekListItemModel> orderWeeks;
                try
                {
                    orderWeeks = (await _orders.GetWeeks(new OrderWeekListRequest { Year = request.Year, Tab = past ? "past" : "all", PageSize = 500, FromWeek = full ? null : near, ToWeek = full ? null : current }, boardFor)).Data?.ListData ?? [];
                }
                finally
                {
                    await Task.WhenAny(Task.WhenAll(weeksTask, factsTask, laterTask)); // không hủy scope khi nhánh còn chạy
                }
                orderWeeks.AddRange(await laterTask);
                var (menuWeeks, menus) = await weeksTask;
                var prefetched = await factsTask;
                var oldDays = full ? [] : await _unitOfWork.DbContext.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && o.Status != OrderStatus.Cancelled && (o.MealDate < near || o.MealDate >= far.AddDays(7))).Select(o => o.MealDate.Date).Distinct().ToListAsync();
                var mondays = menuWeeks.Select(m => m.WeekStart.Date).Concat(orderWeeks.Select(o => o.WeekStart.Date)).Concat(oldDays.Select(OrderService.MondayOf)).Append(current.AddDays(7)).Append(current)
                    .Where(m => request.Year == null || m.Year == request.Year || m.AddDays(6).Year == request.Year)
                    .Distinct().OrderByDescending(m => m).ToList();

                var result = new WeekPlanListModel { CanSeeMoney = ctx.Money, Enabled = WeekPlanRules.On(_rules), NextWeek = current.AddDays(7) };
                foreach (var monday in mondays)
                {
                    var mi = menuWeeks.FirstOrDefault(m => m.WeekStart.Date == monday);
                    var oi = orderWeeks.FirstOrDefault(o => o.WeekStart.Date == monday);
                    Menu? menu = mi != null ? menus.GetValueOrDefault(mi.MenuId) : null;
                    bool recent = monday.AddDays(6) >= today;
                    WeekFacts facts;
                    if (mi != null && prefetched.TryGetValue(monday, out var pf) && ReferenceEquals(pf.Menu, mi))
                    {
                        pf.Order = oi;
                        facts = pf;
                    }
                    else
                    {
                        facts = await FactsAsync(monday, mi, oi, ctx, menu, recent);
                    }
                    var it = BuildItem(facts);
                    if (oi == null && !full && monday > far && it.State is "PLAN_DRAFT" or "PORTION")
                    {
                        // Tuần xa (> 8 tuần tới) chưa tính số suất trong danh sách (QĐ14) – không báo "trình kế hoạch" khi chưa biết số.
                        (it.NextWho, it.NextWhat, it.NextDue) = (null, "Mở tuần để xem số suất", null);
                    }
                    FillMoney(it, oi?.Board, ctx.Money, WeekPlanRules.Published(menu));
                    result.ListData.Add(it);
                }
                result.TabCounts["all"] = result.ListData.Count;
                foreach (var t in new[] { "lap", "cho", "ok", "run", "past" })
                {
                    result.TabCounts[t] = result.ListData.Count(x => x.Tab == t);
                }
                string tab = (request.Tab ?? "all").Trim().ToLowerInvariant();
                if (tab != "all")
                {
                    result.ListData = result.ListData.Where(x => x.Tab == tab).ToList();
                }
                return Result<WeekPlanListModel>.Success(result, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                throw;
            }
        }

        public async Task<WeekPlanItemModel?> GetItemAsync(DateTime monday)
        {
            if (!WeekPlanRules.On(_rules))
            {
                return null;
            }
            var detail = await DetailCoreAsync(OrderService.MondayOf(monday), false);
            return detail.Item;
        }

        public async Task<IResult<WeekPlanDetailModel>> GetDetail(WeekPlanWeekRequest request)
        {
            try
            {
                return Result<WeekPlanDetailModel>.Success(await DetailCoreAsync(OrderService.MondayOf(request.WeekStart ?? _clock.Today.AddDays(7)), true), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<WeekMenuCostModel>> GetMenuCost(WeekMenuCostRequest request)
        {
            var part = (request.Key ?? string.Empty).Split('|');
            if (part.Length != 4 || !Guid.TryParse(part[0], out var menuId) || !int.TryParse(part[1], out int day) || day is < 0 or > 6 || !int.TryParse(part[3], out int option))
            {
                return Result<WeekMenuCostModel>.Fail(ConstantHelper.Message.ModelStateMessage);
            }
            var db = _unitOfWork.DbContext;
            var ctx = await CtxAsync();
            DateTime date = OrderService.MondayOf(request.WeekStart ?? _clock.Today).AddDays(day);
            var menu = await db.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId && !m.IsDeleted);
            var opt = menu == null ? null : MenuOptionRules.Of((await MenuOptionRules.ForDaysAsync(db, [menuId], [date], true))[date], menuId, part[2]).FirstOrDefault(o => o.OptionNo == option);
            if (opt == null)
            {
                return Result<WeekMenuCostModel>.Fail("Lựa chọn này không còn món trong thực đơn, tải lại màn hình");
            }
            bool money = ctx.Money && WeekPlanRules.Published(menu);
            var recipes = new List<(MenuOptionDishModel Dish, decimal Servings, List<ProductionRules.SnapshotLine> Lines)>();
            foreach (var d in opt.ListDish)
            {
                var (recipe, _, lines) = await ProductionRules.SelectRecipeAsync(db, d.DishId, date, _rules.DishPortion.Enabled);
                recipes.Add((d, recipe?.StandardOutputQty is > 0 ? recipe.StandardOutputQty.Value : _rules.RecipeStandardServings, recipe == null ? [] : lines));
            }
            var ingredientIds = recipes.SelectMany(r => r.Lines).Select(l => l.IngredientId).Distinct().ToList();
            var unitIds = recipes.SelectMany(r => r.Lines).Select(l => l.UnitId).Distinct().ToList();
            var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            var grams = (await DishPortionRules.LoadUnitsAsync(db)).Grams;
            string Line(ProductionRules.SnapshotLine l, decimal servings, decimal perMeal)
            {
                decimal q = l.Quantity / servings * perMeal;
                bool weight = grams.TryGetValue(l.UnitId, out decimal g) && g > 0;
                return $"{ingredients.GetValueOrDefault(l.IngredientId)} {(weight ? q * g : q).ToString("#,0.##", Vi)} {(weight ? "g" : units.GetValueOrDefault(l.UnitId)?.Trim().ToLowerInvariant())}";
            }
            return Result<WeekMenuCostModel>.Success(new WeekMenuCostModel
            {
                Name = opt.OptionName ?? opt.SetName, UnitCost = money ? opt.Cost : null,
                ListDish = [.. recipes.Select(r => new WeekBoardDishModel
                {
                    DishId = r.Dish.DishId, Name = r.Dish.DishName, Cost = money ? r.Dish.Cost : null, Missing = r.Dish.Cost == null,
                    PortionText = r.Lines.Count == 0 ? null : string.Join(" · ", r.Lines.Select(l => Line(l, r.Servings, r.Dish.PerMeal))),
                })],
            }, ConstantHelper.Message.GetAllSuccessfully);
        }

        private async Task<WeekPlanDetailModel> DetailCoreAsync(DateTime monday, bool full)
        {
            var ctx = await CtxAsync();
            var db = _unitOfWork.DbContext;
            var mi = (await _menus.GetWeeks(new MenuWeekListRequest { Year = monday.Year, Tab = "all", PageSize = 500 })).Data?.ListData.FirstOrDefault(m => m.WeekStart.Date == monday)
                ?? (monday.AddDays(6).Year != monday.Year ? (await _menus.GetWeeks(new MenuWeekListRequest { Year = monday.AddDays(6).Year, Tab = "all", PageSize = 500 })).Data?.ListData.FirstOrDefault(m => m.WeekStart.Date == monday) : null);
            // KHT-FIX-1: cùng thực đơn với danh sách (bản danh sách Thực đơn tuần chọn) – tránh danh sách và chi tiết báo hai tình trạng khác nhau.
            var menu = mi != null && mi.MenuId != Guid.Empty
                ? await db.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == mi.MenuId && !m.IsDeleted) ?? await WeekPlanRules.CommonMenuAsync(db, monday, monday.AddDays(6) < _clock.Today)
                : await WeekPlanRules.CommonMenuAsync(db, monday, monday.AddDays(6) < _clock.Today);
            var oi = (await _orders.GetWeeks(new OrderWeekListRequest { Tab = "all", PageSize = 500, FromWeek = monday, ToWeek = monday }, _ => false)).Data?.ListData.FirstOrDefault(o => o.WeekStart.Date == monday);
            var facts = await FactsAsync(monday, mi, oi, ctx, menu, true);
            var it = BuildItem(facts);
            var model = new WeekPlanDetailModel { Item = it, CanSeeMoney = ctx.Money, Enabled = WeekPlanRules.On(_rules) };
            if (!full)
            {
                return model;
            }
            var board = await _orders.GetWeekBoardAsync(monday, oi?.Overview, true);
            it.Portions = board.Portions;
            FillMoney(it, board, ctx.Money, facts.MenuPublished);
            model.Board = board;
            model.PlanMoney = new WeekMoneyModel { Portions = board.Portions, Revenue = board.Revenue, Cost = board.Cost, FcPct = board.FcPct, Profit = board.Profit };
            if (!ctx.Money || !facts.MenuPublished)
            {
                OrderService.StripBoardMoney(board);
            }

            // Khóa theo thao tác (nút xám + lý do – D-228 b).
            string range = $"{monday:dd/MM} – {monday.AddDays(6):dd/MM}";
            if (model.Enabled && !facts.MenuPublished)
            {
                string why = $"Thực đơn tuần {range} chưa được Tổng giám đốc duyệt công bố";
                model.Locks["sendCustomer"] = why;
                model.Locks["customerMenu"] = why;
                model.Locks["submitPlan"] = why;
            }
            if (it.IsPast)
            {
                model.Locks["customerMenu"] = $"Tuần {range} đã qua, không thêm hay đổi menu được nữa"; // KHT-FIX-3: tuần đã qua chỉ xem
            }
            if (facts.PlanOpen != null)
            {
                model.Locks["salesEdit"] = string.Format(ConstantHelper.Message.WeekPlanPendingLocked, monday.ToString("dd/MM"), facts.PlanOpen.RequestNo);
                model.Locks["submitPlan"] = "Kế hoạch đang chờ duyệt";
            }
            if (it.IsPast)
            {
                model.Locks["submitPlan"] = ConstantHelper.Message.WeekPlanPast;
            }
            else if (it.State == "RUN" && facts.PlanOpen == null)
            {
                model.Locks["submitPlan"] = it.RunUnapproved ? "Tuần đang chạy, không trình duyệt kế hoạch được nữa" : "Tuần đang chạy";
            }
            else if (facts.PlanApproved != null && it.AfterCutoff && facts.PlanOpen == null)
            {
                model.Locks["submitPlan"] = string.Format(ConstantHelper.Message.WeekPlanAfterCutoff, it.WeekLockAt?.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture));
            }
            if (!model.Enabled)
            {
                model.Locks["submitPlan"] = ConstantHelper.Message.WeekPlanNotOn;
            }

            // Khác biệt: đang chờ → so bản đã trình; đã duyệt → so bản đã duyệt.
            if (menu != null && (facts.PlanOpen ?? facts.PlanApproved) is { } basis)
            {
                var (state, proposed) = ApprovalRequestService.UnwrapPayload(basis.PayloadJson);
                var old = ParseSnap(state);
                if (proposed != null && JsonConvert.DeserializeObject<PlanProposal>(proposed) is { } pp)
                {
                    bool see = ctx.Money && facts.MenuPublished && pp.Revenue > 0;
                    model.Basis = new WeekMoneyModel
                    {
                        Portions = pp.Portions, Revenue = see ? pp.Revenue : null, Cost = see ? pp.Cost : null, Profit = see ? pp.Revenue - pp.Cost : null, FcPct = see ? Math.Round(pp.Cost / pp.Revenue * 100m, 1) : null,
                    };
                }
                // Không dùng oi.Overview: bản rút gọn của danh sách tuần không có menu theo điểm (ListSet) → báo thay đổi giả "Menu của khách".
                model.ListDiff = facts.PlanOpen != null ? Diff(old, await SnapAsync(menu)) : facts.DiffSinceApproved ?? Diff(old, await ExcuseSpecialAsync(old, await SnapAsync(menu), monday));
                model.DiffBase = facts.PlanOpen != null ? "SUBMITTED" : "APPROVED";
            }
            model.ListWarn = Warnings(it, mi);
            // D-232 (n): suất chưa có món không tính được tiền – phải nêu khi trình, khi duyệt.
            if (board.NoDish > 0)
            {
                model.ListWarn.Add(string.Format(ConstantHelper.Message.WeekPlanNoDish, ProductionRules.NumVi(board.NoDish)));
            }
            if (ctx.Money && board.MissingCost > 0)
            {
                model.ListWarn.Add(string.Format(ConstantHelper.Message.WeekPlanMissingCost, board.MissingCost));
            }
            model.ListHistory = await HistoryAsync(menu);
            model.ListStage = await StagesAsync(facts, it);
            model.NeedConvert = ctx.MenuEdit && MenuService.CanConvertToLc(menu, _rules, _clock.Today);
            // YCD-2: yêu cầu riêng của tuần (không tính Đã bỏ / Đã thay / Hết hạn).
            var sp = await _unitOfWork.DbContext.MealSpecialRequest.AsNoTracking()
                .Where(r => !r.IsDeleted && r.WeekStart == monday && (r.Status == MealSpecialRequestStatus.Pending || r.Status == MealSpecialRequestStatus.Approved || r.Status == MealSpecialRequestStatus.Rejected))
                .Select(r => new { r.SubmissionId, r.Status }).ToListAsync();
            model.SpecialCount = sp.Select(r => r.SubmissionId).Distinct().Count();
            model.SpecialPending = sp.Count(r => r.Status == MealSpecialRequestStatus.Pending);
            model.SpecialPendingGroups = sp.Where(r => r.Status == MealSpecialRequestStatus.Pending).Select(r => r.SubmissionId).Distinct().Count();
            model.SpecialApproved = sp.Where(r => r.Status == MealSpecialRequestStatus.Approved).Select(r => r.SubmissionId).Distinct().Count();
            // YCD-4 [w4b] (D-230 o, q): còn yêu cầu chưa quyết → kế hoạch đang tính theo chuẩn (không chặn trình / duyệt).
            // YCD-4 [w3], [w4a]: định lượng khác chuẩn theo món (đã duyệt → dòng riêng ở Tổng hợp; chờ duyệt → số gam trong Cần chú ý).
            var (portions, portionGone) = await PortionLinesAsync(monday);
            model.ListWarn.AddRange(portionGone);
            model.ListPortion = [.. portions.Where(p => p.Status == MealSpecialRequestStatus.Approved)];
            if (model.SpecialPendingGroups > 0)
            {
                var wait = portions.Where(p => p.Status == MealSpecialRequestStatus.Pending).ToList();
                string detail = wait.Count == 0 ? string.Empty
                    : " (" + string.Join(", ", wait.Take(3).Select(p => $"{p.DishName} {p.StandardText} → {p.SizeText}")) + (wait.Count > 3 ? $", còn {wait.Count - 3} món" : string.Empty) + ")";
                model.ListWarn.Add($"{model.SpecialPendingGroups} yêu cầu đặc biệt chưa quyết, đang tính theo chuẩn{detail}");
            }
            model.ListStep = Steps(it, facts, model);
            model.CanSubmit = model.Enabled && !model.Locks.ContainsKey("submitPlan") && ctx.SalesEdit
                && (facts.PlanApproved == null || facts.ChangedSinceApproved > 0 || it.State == "PLAN_BACK");
            model.CanRecall = facts.PlanOpen != null && ctx.SalesEdit;
            model.CanDecide = facts.CanPlanDecide;
            return model;
        }

        private static List<string> Warnings(WeekPlanItemModel it, MenuWeekListItemModel? mi)
        {
            var list = new List<string>();
            int open = Math.Max(0, it.Points - it.ConfirmedPoints);
            if (open > 0)
            {
                list.Add($"{open} điểm giao chưa xác nhận số suất (khách im lặng = đồng ý lúc chốt tuần)");
            }
            if (it.UnsentPoints > 0)
            {
                list.Add($"{it.UnsentPoints} điểm giao chưa gửi phiếu cho khách");
            }
            if (mi?.WarnCount > 0)
            {
                list.Add($"Thực đơn còn {mi.WarnCount} cảnh báo (FC vượt mục tiêu / trùng món)");
            }
            if (it.FcPct is { } fc && fc > 0 && mi?.AvgFcPct is { } && fc > 100)
            {
                list.Add($"FC bình quân {fc.ToString("0.#", CultureInfo.GetCultureInfo("vi-VN"))} % – giá nguyên liệu cao hơn giá bán");
            }
            return list;
        }

        private static List<WeekPlanStepModel> Steps(WeekPlanItemModel it, WeekFacts f, WeekPlanDetailModel model)
        {
            bool pub = f.MenuPublished;
            int open = Math.Max(0, it.Points - it.ConfirmedPoints);
            return
            [
                new() { No = 1, Name = "Thực đơn tuần", State = pub ? "done" : "doing",
                    Summary = pub ? "Đã công bố" : it.MenuStateName + (it.EmptyCells > 0 ? $" · còn {it.EmptyCells} bữa trống" : "") },
                new() { No = 2, Name = "Đăng ký suất", State = open == 0 && it.Points > 0 ? "done" : "doing",
                    Summary = $"{it.ConfirmedPoints}/{it.Points} điểm giao đã chốt · {it.Portions.ToString("#,0", Vi)} suất" },
                new() { No = 3, Name = "Khách hàng và món ăn", State = !model.Enabled || !pub ? "lock" : "doing",
                    LockReason = !model.Enabled ? ConstantHelper.Message.WeekPlanStepNotOn : pub ? null : model.Locks.GetValueOrDefault("customerMenu") ?? MenuNotPublished(it),
                    LockShort = !model.Enabled ? "Chưa bật" : pub ? null : "Chờ bước 1", // YCD-2 (D-230 u, mockup C): chữ phụ = yêu cầu đang chờ / số yêu cầu / Theo chuẩn.
                    Summary = !pub ? null : model.SpecialPendingGroups > 0 ? $"{model.SpecialPendingGroups} chờ TGĐ duyệt" : model.SpecialCount > 0 ? $"{model.SpecialCount} yêu cầu" : "Theo chuẩn" },
                new() { No = 4, Name = "Duyệt kế hoạch", State = it.RunUnapproved && pub ? "warn" : it.State == "PAST" ? (f.PlanApproved != null || !model.Enabled ? "done" : "wait") : it.State is "PLAN_OK" or "RUN" ? "done" : !model.Enabled || !pub ? "lock" : "doing",
                    LockReason = !model.Enabled ? ConstantHelper.Message.WeekPlanStepNotOn : pub ? null : model.Locks.GetValueOrDefault("submitPlan") ?? MenuNotPublished(it),
                    LockShort = it.State is "PLAN_OK" or "RUN" or "PAST" ? null : !model.Enabled ? "Chưa bật" : pub ? null : "Chờ bước 1",
                    Summary = it.State is "PLAN_WAIT" or "PLAN_OK" or "PLAN_ADJ" or "PLAN_BACK" or "RUN" or "PAST" ? it.StateName : !pub ? null : it.AfterCutoff ? "Chưa trình – quá mốc chốt" : "Chưa trình" },
            ];
        }

        private static string MenuNotPublished(WeekPlanItemModel it)
            => $"Thực đơn tuần {it.WeekStart:dd/MM} – {it.WeekStart.AddDays(6):dd/MM} được duyệt và công bố thì mới làm được bước này.";

        private async Task<List<WeekPlanHistoryModel>> HistoryAsync(Menu? menu)
        {
            if (menu == null)
            {
                return [];
            }
            var db = _unitOfWork.DbContext;
            var rows = await (from a in db.ApprovalRequest.AsNoTracking()
                              join d in db.ApprovalDecision.AsNoTracking() on a.Id equals d.ApprovalRequestId
                              where !a.IsDeleted && a.BusinessId == menu.Id && (a.BusinessType == WeekPlanRules.MenuBusinessType || a.BusinessType == WeekPlanRules.PlanBusinessType)
                              select new { a.RequestNo, a.BusinessType, d.DecisionCode, d.DecidedAt, d.DecidedBy, d.Comment }).ToListAsync();
            var subs = await db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessId == menu.Id && (a.BusinessType == WeekPlanRules.MenuBusinessType || a.BusinessType == WeekPlanRules.PlanBusinessType))
                .Select(a => new { a.RequestNo, a.BusinessType, a.RequestedAt, a.RequestedBy }).ToListAsync();
            var names = await CommonAccess.UserNamesAsync(db, rows.Select(r => (Guid?)r.DecidedBy).Concat(subs.Select(s => s.RequestedBy)).Distinct());
            string Kind(string? t) => t == WeekPlanRules.MenuBusinessType ? "Thực đơn" : "Kế hoạch";
            return subs.Select(s => new WeekPlanHistoryModel { RequestNo = s.RequestNo, Type = Kind(s.BusinessType), At = s.RequestedAt, Who = s.RequestedBy is { } u ? names.GetValueOrDefault(u) : null, What = "Trình duyệt" })
                .Concat(rows.Select(r => new WeekPlanHistoryModel
                {
                    RequestNo = r.RequestNo, Type = Kind(r.BusinessType), At = r.DecidedAt, Who = names.GetValueOrDefault(r.DecidedBy), Note = r.Comment,
                    What = r.DecisionCode switch { "APPROVE" => r.Comment?.Contains(ConstantHelper.Message.WeekPlanDelegateNote) == true ? "Duyệt thay" : "Duyệt", "REJECT" => "Trả lại", "CANCEL" => "Rút lại", "EXPIRE" => "Hết hạn", _ => r.DecisionCode },
                }))
                .OrderByDescending(h => h.At).ToList();
        }

        /// <summary>D-232 (m): dải duyệt bước 4 – Kinh doanh trình → COO → Tổng giám đốc của lần trình gần nhất.</summary>
        private async Task<List<WeekPlanStageModel>> StagesAsync(WeekFacts f, WeekPlanItemModel it)
        {
            var stages = new List<WeekPlanStageModel> { new() { Name = "Kinh doanh trình" }, new() { Name = "COO" }, new() { Name = "Tổng giám đốc" } };
            var req = f.PlanOpen ?? f.PlanLastClosed ?? f.PlanApproved;
            // Đang điều chỉnh (mockup ke-hoach-tuan): phải trình lại từ đầu, dải quay về chặng Kinh doanh trình; lần duyệt trước xem ở Lịch sử duyệt.
            if (req == null || it.State == "PLAN_ADJ")
            {
                (stages[0].State, stages[0].Text) = it.State is "RUN" or "PAST" ? ("wait", "Không trình") : ("doing", it.State == "PLAN_ADJ" ? "Chưa trình lại" : "Chưa trình");
                stages[0].DueAt = it.State is "RUN" or "PAST" ? null : it.WeekLockAt;
                return stages;
            }
            var db = _unitOfWork.DbContext;
            var steps = await db.ApprovalStep.AsNoTracking().Where(s => s.ApprovalRequestId == req.Id && !s.IsDeleted).Select(s => new { s.Id, s.StepNo, s.DueAt }).ToListAsync();
            var decisions = await db.ApprovalDecision.AsNoTracking().Where(d => d.ApprovalRequestId == req.Id).OrderBy(d => d.DecidedAt)
                .Select(d => new { d.ApprovalStepId, d.DecisionCode, d.DecidedAt, d.DecidedBy, d.Comment }).ToListAsync();
            var names = await CommonAccess.UserNamesAsync(db, decisions.Select(d => (Guid?)d.DecidedBy).Append(req.RequestedBy).Distinct());
            (stages[0].State, stages[0].At, stages[0].Who, stages[0].Text) = ("done", req.RequestedAt, req.RequestedBy is { } u ? names.GetValueOrDefault(u) : null, "Đã trình");
            foreach (int no in new[] { 1, 2 })
            {
                var stage = stages[no];
                var step = steps.FirstOrDefault(s => s.StepNo == no);
                var d = decisions.LastOrDefault(x => step != null && x.ApprovalStepId == step.Id);
                if (d != null && d.DecisionCode is "APPROVE" or "REJECT")
                {
                    (stage.State, stage.Text) = d!.DecisionCode == "APPROVE" ? ("done", d.Comment?.Contains(ConstantHelper.Message.WeekPlanDelegateNote) == true ? "Đã duyệt thay" : "Đã duyệt") : ("back", "Trả lại");
                    (stage.At, stage.Who, stage.Note) = (d.DecidedAt, names.GetValueOrDefault(d.DecidedBy), d.Comment);
                }
                else if (f.PlanOpen != null && (f.PlanOpen.CurrentStepNo ?? 1) == no)
                {
                    (stage.State, stage.Text, stage.DueAt) = ("doing", "Chờ duyệt", step?.DueAt ?? it.WeekLockAt);
                }
            }
            return stages;
        }

        // ------------------------------------------------------------------ trình / rút lại / duyệt kế hoạch

        public async Task<IResult<bool>> Submit(WeekPlanSubmitRequest request)
        {
            try
            {
                if (!WeekPlanRules.On(_rules))
                {
                    return Result<bool>.Fail(ConstantHelper.Message.WeekPlanNotOn);
                }
                DateTime monday = OrderService.MondayOf(request.WeekStart ?? _clock.Today.AddDays(7));
                var detail = await DetailCoreAsync(monday, true);
                var menu = await WeekPlanRules.CommonMenuAsync(_unitOfWork.DbContext, monday);
                if (menu == null)
                {
                    return Result<bool>.Fail(ConstantHelper.Message.WeekPlanNoMenu);
                }
                if (!WeekPlanRules.Published(menu))
                {
                    return Result<bool>.Fail(ConstantHelper.Message.WeekPlanMenuNotPublishedSubmit);
                }
                if (detail.Locks.TryGetValue("submitPlan", out var lockWhy))
                {
                    return Result<bool>.Fail(lockWhy);
                }
                if (!detail.CanSubmit)
                {
                    return Result<bool>.Fail(ConstantHelper.Message.WeekPlanNothingToSubmit);
                }
                if (detail.ListWarn.Count > 0 && !request.WarningsSeen)
                {
                    return Result<bool>.Fail(string.Format(ConstantHelper.Message.MenuWeekNeedSeen, detail.ListWarn.Count));
                }
                var proposal = new PlanProposal
                {
                    // Tiền lấy từ bảng số dùng chung, không phụ thuộc quyền xem tiền của người trình (chỗ hiện vẫn kiểm quyền).
                    Portions = detail.PlanMoney?.Portions ?? 0, Revenue = detail.PlanMoney?.Revenue ?? 0, Cost = detail.PlanMoney?.Cost ?? 0,
                    Points = detail.Item.Points, ConfirmedPoints = detail.Item.ConfirmedPoints, Note = request.Note?.Trim(), Warnings = detail.ListWarn,
                };
                using var tran = await _unitOfWork.OpenTransaction();
                try
                {
                    var (_, error) = await Approvals.CreateAsync(WeekPlanRules.PlanBusinessType, menu.Id, JsonConvert.SerializeObject(proposal));
                    if (error != null)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<bool>.Fail(error);
                    }
                    _unitOfWork.CommitTransaction();
                }
                catch
                {
                    _unitOfWork.RollbackTransaction();
                    throw;
                }
                return Result<bool>.Success(true, string.Format(ConstantHelper.Message.WeekPlanSubmitted, monday.ToString("dd/MM")));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Submit: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<bool>> Recall(WeekPlanRecallRequest request)
        {
            try
            {
                DateTime monday = OrderService.MondayOf(request.WeekStart ?? _clock.Today.AddDays(7));
                var menu = await WeekPlanRules.CommonMenuAsync(_unitOfWork.DbContext, monday);
                if (menu == null || await WeekPlanRules.OpenRequestAsync(_unitOfWork.DbContext, WeekPlanRules.PlanBusinessType, menu.Id) is not { } open)
                {
                    return Result<bool>.Fail(string.Format(ConstantHelper.Message.CommonRecordNotFound, "kế hoạch tuần đang chờ duyệt"));
                }
                return await Approvals.CancelForBusinessAsync(open.Id, string.IsNullOrWhiteSpace(request.Reason) ? "Rút lại để sửa" : request.Reason.Trim());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Recall: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<bool>> Decide(WeekPlanDecideRequest request)
        {
            try
            {
                DateTime monday = OrderService.MondayOf(request.WeekStart ?? _clock.Today.AddDays(7));
                var db = _unitOfWork.DbContext;
                var menu = await WeekPlanRules.CommonMenuAsync(db, monday);
                if (menu == null || await WeekPlanRules.OpenRequestAsync(db, WeekPlanRules.PlanBusinessType, menu.Id) is not { } open)
                {
                    return Result<bool>.Fail(string.Format(ConstantHelper.Message.CommonRecordNotFound, "kế hoạch tuần đang chờ duyệt"));
                }
                if (request.Approve)
                {
                    // AC8: khách trả lời trong lúc chờ duyệt → số vẫn lưu; người duyệt phải xem bảng thay đổi rồi mới duyệt được.
                    string? oldState = ApprovalRequestService.UnwrapPayload(open.PayloadJson).State;
                    var now = await SnapAsync(menu);
                    var diff = Diff(ParseSnap(oldState), now);
                    if (diff.Count > 0 || oldState != JsonConvert.SerializeObject(now)) // cách chụp đổi (bản trình trước KHT-FIX-3) mà nội dung không đổi → chụp lại, không bắt xem
                    {
                        if (diff.Count > 0 && !request.ChangesSeen)
                        {
                            return Result<bool>.Fail(string.Format(ConstantHelper.Message.WeekPlanChanged, diff.Count));
                        }
                        var (canDecide, reason) = await Approvals.CanDecideAsync(WeekPlanRules.PlanBusinessType, menu.Id);
                        if (!canDecide)
                        {
                            return Result<bool>.Fail(reason ?? ConstantHelper.Message.ApprovalNoRight);
                        }
                        if (await Approvals.RefreshStateAsync(open.Id) is { } refreshError)
                        {
                            return Result<bool>.Fail(refreshError);
                        }
                    }
                    var proposal = JsonConvert.DeserializeObject<PlanProposal>(ApprovalRequestService.UnwrapPayload(open.PayloadJson).Proposal ?? "{}");
                    if (proposal?.Warnings.Count > 0 && !request.WarningsSeen)
                    {
                        return Result<bool>.Fail(string.Format(ConstantHelper.Message.MenuWeekNeedSeen, proposal.Warnings.Count));
                    }
                }
                return await Approvals.Decide(new ApprovalDecideRequest { Id = open.Id, Approve = request.Approve, Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim() });
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Decide: ", ex.ToString()));
                throw;
            }
        }

        // ------------------------------------------------------------------ bước 3: lấy menu riêng tuần trước cho tất cả khách

        public async Task<IResult<WeekPlanCopyAllModel>> CopyAllSets(WeekPlanWeekRequest request, bool apply)
        {
            try
            {
                DateTime monday = OrderService.MondayOf(request.WeekStart ?? _clock.Today.AddDays(7));
                var overview = (await _orders.GetWeekOverview(new OrderWeekOverviewRequest { WeekStart = monday })).Data;
                // Tốc độ: điểm tuần trước không có menu riêng (ExtraSets = 0 – cùng nguồn dòng đơn lựa chọn ≠ mặc định) → bỏ qua ngay, không dựng lại cả tuần.
                var prevOv = (await _orders.GetWeekOverview(new OrderWeekOverviewRequest { WeekStart = monday.AddDays(-7) })).Data;
                var withSets = (prevOv?.ListCustomer ?? []).SelectMany(c => c.ListPoint).Where(p => p.ExtraSets > 0).Select(p => p.DeliveryLocationId).ToHashSet();
                var model = new WeekPlanCopyAllModel { Applied = apply };
                foreach (var c in overview?.ListCustomer ?? [])
                {
                    foreach (var p in c.ListPoint)
                    {
                        var row = new WeekPlanCopyPointModel { DeliveryLocationId = p.DeliveryLocationId, CustomerName = c.CustomerName, LocationName = p.LocationName };
                        if (!withSets.Contains(p.DeliveryLocationId))
                        {
                            (row.Result, row.Message) = ("SKIP", "Tuần trước không có menu riêng để lấy");
                            model.ListPoint.Add(row);
                            continue;
                        }
                        try
                        {
                            // Dùng đúng CopyPreviousSets cũ (mọi kiểm giữ nguyên) – từng điểm riêng: một điểm lỗi không làm hỏng điểm khác; chạy lại không cộng trùng
                            // (menu đã có tuần này thì bỏ qua).
                            var r = await _orders.CopyPreviousSets(new OrderWeekRequest { WeekStart = monday, CustomerId = c.CustomerId, DeliveryLocationId = p.DeliveryLocationId }, apply);
                            if (r.ResponseCode != 200 || r.Data == null)
                            {
                                (row.Result, row.Message) = ("ERROR", r.ResponseMessage);
                            }
                            else
                            {
                                row.SetCount = apply ? r.Data.CopiedCount : r.Data.CanCopyCount;
                                row.Result = row.SetCount > 0 ? "OK" : "SKIP";
                                row.Message = row.SetCount > 0 ? null
                                    : r.Data.ListItem.Where(i => !i.CanCopy).Select(i => i.Reason).FirstOrDefault() ?? "Tuần trước không có menu riêng để lấy";
                            }
                        }
                        catch (Exception ex)
                        {
                            Log.Error(string.Concat("[", GetType().Name, "]", " CopyAllSets point ", p.DeliveryLocationId, ": ", ex.ToString()));
                            (row.Result, row.Message) = ("ERROR", ConstantHelper.Message.InternalServer);
                        }
                        model.ListPoint.Add(row);
                    }
                }
                model.PointCount = model.ListPoint.Count;
                model.OkCount = model.ListPoint.Count(x => x.Result == "OK");
                model.ErrorCount = model.ListPoint.Count(x => x.Result == "ERROR");
                model.SkipCount = model.ListPoint.Count(x => x.Result == "SKIP");
                return Result<WeekPlanCopyAllModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyAllSets: ", ex.ToString()));
                throw;
            }
        }
    }
}

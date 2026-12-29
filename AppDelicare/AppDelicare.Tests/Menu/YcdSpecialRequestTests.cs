using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Menu.MktTestSeed;
using DlmWorld = AppDelicare.Tests.Production.DishPortionDlmTests;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// YCD-1 … YCD-5 (D-230 k → w): yêu cầu đặc biệt theo tuần, Tổng giám đốc duyệt.
    /// Số tính tay (đổi menu): 2 điểm × 5 ngày × 100 suất Trưa menu chính; điểm 1 xin Menu phụ 1 cả T2 – T6 → 5 ô chờ duyệt, đơn giữ 100 suất menu chính / ô;
    /// duyệt → điểm 1 có 0 menu chính + 100 Menu phụ 1 mỗi ngày, điểm 2 giữ nguyên.
    /// Số tính tay (định lượng): khách A 200 suất cá kho xin 350 g (chuẩn 300 g) → dòng "350 g · 200 suất", thực đơn gửi khách A in 350 g, khách B in 300 g.
    /// </summary>
    public class YcdSpecialRequestTests
    {
        private static async Task<Seed> LcSeedAsync()
        {
            var s = await SeedAsync(f => { f.Settings["BusinessRules:WeekPlan:Enabled"] = "true"; f.Settings["BusinessRules:DishPortion:Enabled"] = "true"; }, points: 3);
            await s.F.SeedAsync(async db =>
            {
                var week = await db.Menu.FirstAsync(m => m.Id == s.Week);
                week.Note = "[Kiểu lập] LC";
                foreach (var l in await db.MenuLine.Where(l => l.MenuId == s.Week).ToListAsync())
                {
                    l.SortOrder = 200 + (l.DishId == s.Rice ? 6 : 1);
                    l.SourceMenuId = null;
                }
                for (int day = 1; day <= 5; day++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = s.Week, DishId = s.DishB, MealType = "TRUA", SequenceNo = 2, DayOfWeek = day, SortOrder = 201, PortionQty = 1 });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = s.Week, DishId = s.Rice, MealType = "TRUA", SequenceNo = 2, DayOfWeek = day, SortOrder = 206, PortionQty = 1, Note = "[Theo menu chính]" });
                }
            });
            return s;
        }

        private static async Task<HttpClient> HundredAsync(Seed s)
        {
            var c = s.F.CreateAuthorizedClient();
            for (int p = 0; p < 2; p++)
            {
                var cells = Enumerable.Range(0, 5).Select(i => new { mealDate = Monday.AddDays(i), contractMealId = s.MealTrua, menuOptionNo = 1, quantity = 100m }).ToArray();
                (await PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = s.Loc[p], weekStart = Monday, listCell = cells })).Ok();
            }
            return c;
        }

        private static object Body(Seed s, Guid set, string? reason)
            => new
            {
                customerId = s.Customer, weekStart = Monday, mealType = "TRUA", mode = "ALL", overwrite = false, reason,
                listDay = Enumerable.Range(0, 5).Select(i => new { mealDate = Monday.AddDays(i), setId = (Guid?)set, toDefault = false }).ToArray(),
                listPart = Array.Empty<object>(), listLocationId = new[] { s.Loc[0] },
            };

        [Fact]
        public async Task Change_menu_dialog_says_menu_not_published_before_ceo_publishes()
        {
            var s = await LcSeedAsync();
            using (s.F)
            {
                using var c = await HundredAsync(s);
                await s.F.SeedAsync(async db => (await db.Menu.FirstAsync(m => m.Id == s.Week)).Status = "Draft");
                // KHT-ALL U10: mở hộp Đổi menu khi thực đơn tuần chưa công bố → báo lý do ngay (không mở hộp "Chưa có món").
                (await PostJson(c, "/api/Order/PreviewChangeMenu", new { customerId = s.Customer, weekStart = Monday, mealType = "TRUA" })).Fail("chưa được Tổng giám đốc duyệt công bố");
            }
        }

        [Fact]
        public async Task Customer_slip_moving_portions_to_side_menu_reports_only_the_moved_portions()
        {
            var s = await LcSeedAsync();
            using (s.F)
            {
                using var c = await HundredAsync(s);
                // KHT-ALL U11 (d): T2 điểm 1 đang 90 menu chính + 10 Menu phụ 1 (đã duyệt); phiếu khách ghi 70 / 30 → 20 suất tăng dồn về menu chính, chờ duyệt
                // (yêu cầu đích 30 suất Menu phụ 1); thông báo nói đúng 20 suất (phần chuyển), không nói tổng đích 30; đơn vẫn 90 / 10.
                await s.F.SeedAsync(async db =>
                {
                    var line = await (from l in db.OrderLine join o in db.Order on l.OrderId equals o.Id where o.DeliveryLocationId == s.Loc[0] && o.MealDate == Monday && l.MenuOptionNo == 1 select l).SingleAsync();
                    line.Quantity = 90;
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = line.OrderId, ContractMealId = line.ContractMealId, MealType = line.MealType, Quantity = 10, MenuId = line.MenuId, MenuOptionNo = 2, ShiftId = line.ShiftId, UnitPrice = line.UnitPrice });
                });
                var cells = new[] { new { mealDate = Monday, contractMealId = s.MealTrua, menuOptionNo = 1, quantity = 70m }, new { mealDate = Monday, contractMealId = s.MealTrua, menuOptionNo = 2, quantity = 30m } };
                var sw = (await PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = s.Loc[0], weekStart = Monday, listCell = cells, menuRequestReason = "Theo phiếu khách gửi lại" })).Ok();
                sw.GetProperty("listWarning").EnumerateArray().Select(w => w.GetString()).Should().Contain(w => w!.StartsWith("Phiếu có 20 suất menu khác menu chính"));
                var mon = await LinesAsync(s, s.Loc[0], Monday);
                (mon.Qty(1), mon.Qty(2)).Should().Be((90m, 10m), "chờ duyệt → đơn giữ nguyên");
                var req = await s.F.QueryAsync(db => db.MealSpecialRequest.AsNoTracking().SingleAsync());
                (req.Status, req.TargetOptionNo, req.Portions).Should().Be(("PENDING", (int?)2, (decimal?)30m));
            }
        }

        [Fact]
        public async Task Plan_summary_counts_whole_point_portion_request_with_the_point_meals()
        {
            var s = await LcSeedAsync();
            using (s.F)
            {
                using var c = await HundredAsync(s);
                // KHT-ALL U12 / U23: yêu cầu 350 g cả bữa của điểm 1 (Portions trống) → dòng "Định lượng khác chuẩn" ghi 100 suất (đơn của điểm), không phải 0.
                await s.F.SeedAsync(db =>
                {
                    db.MealSpecialRequest.Add(new MealSpecialRequest
                    {
                        Id = Guid.NewGuid(), SubmissionId = Guid.NewGuid(), RequestType = "PORTION", WeekStart = Monday, MealDate = Monday, MealType = "TRUA", CustomerId = s.Customer, DeliveryLocationId = s.Loc[0],
                        DishId = s.DishA, StandardSize = 300, RequestedSize = 350, Reason = "Làm ca nặng", Status = "APPROVED", DecidedAt = Monday.AddDays(-2),
                    });
                    return Task.CompletedTask;
                });
                var d = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={Monday:yyyy-MM-dd}")).Ok();
                var line = d.GetProperty("listPortion").EnumerateArray().Single();
                (line.GetProperty("portions").GetDecimal(), line.GetProperty("sizeText").GetString()).Should().Be((100m, "350 g"));
            }
        }

        [Fact]
        public async Task Approved_portion_for_a_dish_no_longer_in_the_meal_is_not_listed_and_warns()
        {
            var s = await LcSeedAsync();
            using (s.F)
            {
                using var c = await HundredAsync(s);
                // KHT-ALL U26: đổi món sau khi duyệt 350 g → món cũ không còn trong bữa của điểm 1 → không còn dòng "Định lượng khác chuẩn", Cần chú ý nêu yêu cầu không áp.
                var gone = Guid.NewGuid();
                await s.F.SeedAsync(db =>
                {
                    db.Dish.Add(new Dish { Id = gone, Code = "U26GONE", Name = "Cá kho đã đổi" });
                    db.MealSpecialRequest.Add(new MealSpecialRequest
                    {
                        Id = Guid.NewGuid(), SubmissionId = Guid.NewGuid(), RequestType = "PORTION", WeekStart = Monday, MealDate = Monday, MealType = "TRUA", CustomerId = s.Customer, DeliveryLocationId = s.Loc[0],
                        DishId = gone, StandardSize = 300, RequestedSize = 350, Reason = "Làm ca nặng", Status = "APPROVED", DecidedAt = Monday.AddDays(-2),
                    });
                    return Task.CompletedTask;
                });
                var d = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={Monday:yyyy-MM-dd}")).Ok();
                d.GetProperty("listPortion").EnumerateArray().Should().BeEmpty();
                d.GetProperty("listWarn").EnumerateArray().Select(w => w.GetString()).Should().Contain(w => w!.Contains("Cá kho đã đổi") && w.Contains("không còn trong bữa trưa") && w.Contains(Monday.ToString("dd/MM")));
            }
        }

        [Fact]
        public async Task Lunch_side_menu_needs_ceo_approval_and_moves_portions_only_when_approved()
        {
            var s = await LcSeedAsync();
            using (s.F)
            {
                using var c = await HundredAsync(s);
                var meta = (await PostJson(c, "/api/Order/PreviewChangeMenu", new { customerId = s.Customer, weekStart = Monday, mealType = "TRUA" })).Ok();
                Guid key = meta.GetProperty("listSet").EnumerateArray().First().GetProperty("setId").GetGuid();

                var pv = (await PostJson(c, "/api/Order/PreviewChangeMenu", Body(s, key, null))).Ok();
                pv.GetProperty("needApprovalCount").GetInt32().Should().Be(5, "Trưa sang Menu phụ 1 phải Tổng giám đốc duyệt");
                (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, key, " "))).Fail("lý do");

                var ap = (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, key, "Công nhân ca nặng"))).Ok();
                (ap.GetProperty("appliedCount").GetInt32(), ap.GetProperty("pendingCount").GetInt32()).Should().Be((0, 5));
                (await LinesAsync(s, s.Loc[0])).Qty(1).Should().Be(100, "chờ duyệt → đơn chưa đổi");
                var rows = await s.F.QueryAsync(db => db.MealSpecialRequest.AsNoTracking().ToListAsync());
                rows.Should().HaveCount(5).And.OnlyContain(r => r.Status == "PENDING" && r.RequestType == "MENU" && r.TargetOptionNo == 2);

                // Bước 3: điểm 1 hiện "Chờ TGĐ duyệt", điểm 2 không có yêu cầu.
                var km = (await c.GetResultAsync($"/api/Order/GetCustomerMenu?weekStart={Monday:yyyy-MM-dd}&mealType=TRUA")).Ok();
                km.GetProperty("pendingCount").GetInt32().Should().BeGreaterThan(0);
                var pts = km.GetProperty("listCustomer").EnumerateArray().Single(x => x.GetProperty("customerId").GetGuid() == s.Customer).GetProperty("listPoint").EnumerateArray().ToList();
                pts.Single(p => p.GetProperty("deliveryLocationId").GetGuid() == s.Loc[0]).GetProperty("requestStateName").GetString().Should().Be("Chờ TGĐ duyệt");
                var p2 = pts.Single(p => p.GetProperty("deliveryLocationId").GetGuid() == s.Loc[1]).GetProperty("requestState");
                (p2.ValueKind == JsonValueKind.Null).Should().BeTrue();

                // Ghi thẳng số menu phụ qua Đăng ký suất tuần → chặn, chỉ đường sang nút Đổi menu.
                var direct = Enumerable.Range(0, 1).Select(i => new { mealDate = Monday, contractMealId = s.MealTrua, menuOptionNo = 2, quantity = 50m }).ToArray();
                var sw = (await PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = s.Loc[1], weekStart = Monday, listCell = direct })).Ok();
                var d0 = sw.GetProperty("listDay").EnumerateArray().Single();
                (d0.GetProperty("action").GetString(), d0.GetProperty("message").GetString()).Should().Match<(string?, string?)>(x => x.Item1 == "ERROR" && x.Item2!.Contains("Tổng giám đốc duyệt"));
                (await LinesAsync(s, s.Loc[1])).Qty(2).Should().Be(0, "bị chặn → không ghi");

                // Tổng giám đốc duyệt → đơn chuyển đúng lựa chọn của tuần; điểm khác giữ nguyên.
                (await PostJson(c, "/api/MealSpecialRequest/Decide", new { submissionId = rows[0].SubmissionId, approve = true })).Ok();
                // KHT-ALL U15 (a): duyệt lần hai không áp lại, báo rõ kết quả cũ (giữ chữ "TGĐ" viết hoa).
                (await PostJson(c, "/api/MealSpecialRequest/Decide", new { submissionId = rows[0].SubmissionId, approve = true })).Fail("đã có kết quả (TGĐ đã duyệt)");
                var mon = await LinesAsync(s, s.Loc[0]);
                (mon.Qty(1), mon.Qty(2)).Should().Be((0m, 100m));
                (await LinesAsync(s, s.Loc[1])).Qty(1).Should().Be(100);
                (await s.F.QueryAsync(db => db.MealSpecialRequest.CountAsync(r => r.Status == "APPROVED"))).Should().Be(5);
                var after = (await c.GetResultAsync($"/api/Order/GetCustomerMenu?weekStart={Monday:yyyy-MM-dd}&mealType=TRUA")).Ok();
                after.GetProperty("listCustomer").EnumerateArray().Single(x => x.GetProperty("customerId").GetGuid() == s.Customer).GetProperty("listPoint").EnumerateArray()
                    .Single(p => p.GetProperty("deliveryLocationId").GetGuid() == s.Loc[0]).GetProperty("requestStateName").GetString().Should().Be("TGĐ đã duyệt");

                // Việc của tôi (admin có quyền duyệt cấp 2): hết yêu cầu chờ → không còn việc duyệt.
                var mine = (await c.GetResultAsync("/api/MyTask/GetMine")).Ok();
                mine.GetProperty("listTask").EnumerateArray().Should().NotContain(t => t.GetProperty("kind").GetString() == "SPECIAL_REQUEST_DECIDE");
            }
        }

        /// <summary>Menu chính 30.000 ₫, Menu phụ 1 = 38.000 ₫ (đúng ngày ăn), giá bán 50.000 ₫; điểm 1 có 100 suất. Đọc thẻ duyệt và nguyên liệu bước 4.</summary>
        private static async Task<(Func<string, Task<JsonElement>> Card, Func<Task<(decimal Cost, decimal Special)>> Board, Guid Side)> SwapCostWorldAsync(Seed s, HttpClient c)
        {
            await s.F.SeedAsync(async db =>
            {
                Guid main = await db.MenuLine.Where(l => l.MenuId == s.Week && l.SequenceNo != 2 && l.DishId != s.Rice).Select(l => l.DishId).FirstAsync();
                foreach (var (dish, cost) in new[] { (main, 30000m), (s.DishB, 38000m), (s.Rice, 0.0001m) })
                {
                    db.StandardCost.Add(new StandardCost { Id = Guid.NewGuid(), DishId = dish, TotalCost = cost, CostPerServing = cost, EffectiveFrom = Monday.AddDays(-30), Status = "Active" });
                }
                foreach (var l in await db.OrderLine.ToListAsync())
                {
                    l.UnitPrice = 50000m;
                }
                foreach (var m in await db.ContractMeal.ToListAsync())
                {
                    m.UnitPrice = 50000m;
                }
            });
            async Task<JsonElement> CardAsync(string status) => (await c.GetResultAsync($"/api/MealSpecialRequest/GetList?WeekStart={Monday:yyyy-MM-dd}&Status={status}")).ListData.EnumerateArray().Single();
            async Task<(decimal, decimal)> BoardAsync()
            {
                var b = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={Monday:yyyy-MM-dd}")).Ok().GetProperty("board");
                return (Math.Round(b.GetProperty("cost").GetDecimal()), Math.Round(b.GetProperty("specialCost").GetDecimal()));
            }
            var meta = (await PostJson(c, "/api/Order/PreviewChangeMenu", new { customerId = s.Customer, weekStart = Monday, mealType = "TRUA" })).Ok();
            return (CardAsync, BoardAsync, meta.GetProperty("listSet").EnumerateArray().First().GetProperty("setId").GetGuid());
        }

        private static (decimal Extra, decimal Before, decimal After) Money(JsonElement card)
            => (card.GetProperty("extraCost").GetDecimal(), card.GetProperty("fcBefore").GetDecimal(), card.GetProperty("fcAfter").GetDecimal());

        [Fact]
        public async Task Menu_change_card_shows_real_extra_cost_equal_to_step_4_increase()
        {
            // KHT-FIX-3 (D-232 n): 5 ngày × 100 suất × (38.000 − 30.000) = 4.000.000 ₫; FC 60 % → 76 %. Duyệt xong thẻ giữ nguyên số, bước 4 tăng đúng chừng đó.
            var s = await LcSeedAsync();
            using (s.F)
            {
                using var c = await HundredAsync(s);
                var (card, board, side) = await SwapCostWorldAsync(s, c);
                var (cost0, special0) = await board();
                (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, side, "Công nhân ca nặng"))).Ok();
                var wait = await card("PENDING");
                Money(wait).Should().Be((4_000_000m, 60m, 76m));
                (await board()).Should().Be((cost0, special0), "chờ duyệt → bước 4 tính theo menu đang ăn");
                var line = wait.GetProperty("listLine").EnumerateArray().Single();
                line.GetProperty("targetMenuName").GetString().Should().Be("Menu phụ 1");
                var days = line.GetProperty("listMenuDay").EnumerateArray().ToList();
                days.Should().HaveCount(5).And.OnlyContain(d => d.GetProperty("fromDish").GetString() != d.GetProperty("toDish").GetString() && d.GetProperty("toDish").GetString()!.Length > 0);

                var ids = wait.GetProperty("listRequestId").EnumerateArray().Select(x => x.GetGuid()).ToArray();
                (await PostJson(c, "/api/MealSpecialRequest/Decide", new { listId = ids, approve = true })).Ok();
                Money(await card("APPROVED")).Should().Be((4_000_000m, 60m, 76m), "đã duyệt: số trước là menu cũ, không phải menu đã đổi");
                (await board()).Should().Be((cost0 + 4_000_000m, special0 + 4_000_000m));
            }
        }

        [Fact]
        public async Task Menu_change_card_counts_only_moved_portions_when_target_is_a_total()
        {
            // T2 đang 90 menu chính + 10 Menu phụ 1; xin TỔNG 30 suất Menu phụ 1 → chỉ 20 suất chuyển = 160.000 ₫; FC (90×30+10×38)/50 = 61,6 % → 64,8 %.
            var s = await LcSeedAsync();
            using (s.F)
            {
                using var c = await HundredAsync(s);
                var (card, board, _) = await SwapCostWorldAsync(s, c);
                await s.F.SeedAsync(async db =>
                {
                    var line = await (from l in db.OrderLine join o in db.Order on l.OrderId equals o.Id where o.DeliveryLocationId == s.Loc[0] && o.MealDate == Monday && l.MenuOptionNo == 1 select l).SingleAsync();
                    line.Quantity = 90;
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = line.OrderId, ContractMealId = line.ContractMealId, MealType = line.MealType, Quantity = 10, MenuId = line.MenuId, MenuOptionNo = 2, ShiftId = line.ShiftId, UnitPrice = 50000m });
                    db.MealSpecialRequest.Add(new MealSpecialRequest { Id = Guid.NewGuid(), CustomerId = s.Customer, DeliveryLocationId = s.Loc[0], WeekStart = Monday, MealDate = Monday, MealType = "TRUA", RequestType = "MENU",
                        TargetOptionNo = 2, Portions = 30, Reason = "Thử", Status = "PENDING", CreatedDate = s.F.Clock.Now });
                });
                var (cost0, _) = await board();
                var wait = await card("PENDING");
                Money(wait).Should().Be((160_000m, 61.6m, 64.8m));
                (await PostJson(c, "/api/MealSpecialRequest/Decide", new { listId = wait.GetProperty("listRequestId").EnumerateArray().Select(x => x.GetGuid()).ToArray(), approve = true })).Ok();
                Money(await card("APPROVED")).Should().Be((160_000m, 61.6m, 64.8m));
                (await board()).Should().Be((cost0 + 160_000m, 160_000m));
            }
        }

        [Fact]
        public async Task Menu_change_card_never_invents_a_number_when_target_dish_has_no_cost()
        {
            var s = await LcSeedAsync();
            using (s.F)
            {
                using var c = await HundredAsync(s);
                var (card, _, side) = await SwapCostWorldAsync(s, c);
                await s.F.SeedAsync(async db =>
                {
                    (await db.StandardCost.SingleAsync(x => x.DishId == s.DishB)).CostPerServing = 0;
                    (await db.StandardCost.SingleAsync(x => x.DishId == s.DishB)).TotalCost = 0;
                    (await db.Dish.SingleAsync(d => d.Id == s.DishB)).StandardCost = 0;
                });
                (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, side, "Công nhân ca nặng"))).Ok();
                var wait = await card("PENDING");
                wait.GetProperty("costMissing").GetBoolean().Should().BeTrue();
                wait.GetProperty("extraCost").GetDecimal().Should().Be(0);
                wait.GetProperty("fcAfter").ValueKind.Should().Be(JsonValueKind.Null);
            }
        }

        [Fact]
        public async Task Pending_request_is_a_ceo_task_and_labels_never_say_bare_approved()
        {
            var w = await DlmWorld.SeedAsync();
            await DlmWorld.RequestAsync(w, 350, status: "PENDING");
            using var c = w.F.CreateAuthorizedClient();
            var mine = (await c.GetResultAsync("/api/MyTask/GetMine")).Ok();
            mine.GetProperty("listTask").EnumerateArray().Select(x => x.GetProperty("kind").GetString()).Should().Contain("SPECIAL_REQUEST_DECIDE");
            var t = mine.GetProperty("listTask").EnumerateArray().Single(x => x.GetProperty("kind").GetString() == "SPECIAL_REQUEST_DECIDE");
            t.GetProperty("title").GetString().Should().Be($"Duyệt 1 yêu cầu đặc biệt của khách – tuần {new DateTime(2035, 6, 4):dd/MM}");
            t.GetProperty("link").GetString().Should().Be("#/wf-inbox");

            var lr = await c.GetResultAsync("/api/MealSpecialRequest/GetList?Status=PENDING"); lr.Code.Should().Be(200); var list = lr.ListData.EnumerateArray().ToList();
            list.Single().GetProperty("statusLabel").GetString().Should().Be("Chờ TGĐ duyệt");
            Model.Helper.MealSpecialRequestStatus.Label("APPROVED").Should().Be("TGĐ đã duyệt");
            Model.Helper.MealSpecialRequestStatus.Label("REJECTED").Should().Be("TGĐ không duyệt");
        }

        [Fact]
        public async Task Step_3_cost_ratio_includes_approved_portions_shows_pending_apart_and_matches_step_4()
        {
            // KHT-FIX-3 (D-232 n). Giá 50.000 ₫, chuẩn 300 g = 30.000 ₫ → 60 %; đã duyệt 350 g = 35.000 ₫ → 70 %; đang chờ 400 g = 40.000 ₫ → "nếu duyệt" 80 %.
            var w = await DlmWorld.SeedAsync();
            using var f = w.F;
            DateTime mon = DlmMonday(w), day = mon.AddDays(1);
            await f.SeedAsync(async db =>
            {
                db.StandardCost.Add(new StandardCost { Id = Guid.NewGuid(), DishId = w.Dish, RecipeId = w.Recipe, TotalCost = 30000, CostPerServing = 30000, EffectiveFrom = mon.AddDays(-30), Status = "Active" });
                foreach (var (cust, order) in new[] { (w.CustA, w.OrderA), (w.CustB, w.OrderB) })
                {
                    Guid contract = Guid.NewGuid(), meal = Guid.NewGuid();
                    db.Contract.Add(new Contract { Id = contract, CustomerId = cust, ContractNumber = "HD" + contract.ToString("N")[..5], Status = "Active", EffectiveFrom = mon.AddDays(-30) });
                    db.ContractMeal.Add(new ContractMeal { Id = meal, ContractId = contract, MealType = "TRUA", MealName = "Trưa", UnitPrice = 50000 });
                    foreach (var l in await db.OrderLine.Where(l => l.OrderId == order).ToListAsync())
                    {
                        l.ContractMealId = meal;
                    }
                }
                foreach (var l in await db.CustomerDeliveryLocation.ToListAsync())
                {
                    l.Status = "Active";
                }
            });
            await DlmWorld.RequestAsync(w, 350);
            using var c = f.CreateAuthorizedClient();
            async Task<(decimal? Fc, decimal? Pending)> CellAsync(Guid loc)
            {
                var m = (await c.GetResultAsync($"/api/Order/GetCustomerMenu?weekStart={mon:yyyy-MM-dd}&mealType=TRUA")).Ok();
                var x = m.GetProperty("listCustomer").EnumerateArray().SelectMany(k => k.GetProperty("listPoint").EnumerateArray()).Single(p => p.GetProperty("deliveryLocationId").GetGuid() == loc)
                    .GetProperty("listCell")[(day - mon).Days];
                decimal? N(string p) => x.GetProperty(p) is { ValueKind: System.Text.Json.JsonValueKind.Number } v ? v.GetDecimal() : null;
                return (N("fcPct"), N("pendingFcPct"));
            }
            (await CellAsync(w.LocA)).Should().Be((70m, (decimal?)null));
            (await CellAsync(w.LocB)).Should().Be((60m, (decimal?)null), "yêu cầu của khách A không đụng khách B");
            var board = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={mon:yyyy-MM-dd}")).Ok().GetProperty("board");
            var four = board.GetProperty("listCustomer").EnumerateArray().SelectMany(k => k.GetProperty("listPoint").EnumerateArray()).ToDictionary(p => p.GetProperty("deliveryLocationId").GetGuid(), p => p.GetProperty("fcPct").GetDecimal());
            (four[w.LocA], four[w.LocB]).Should().Be((70m, 60m), "bước 3 và bước 4 cùng một số");
            await DlmWorld.RequestAsync(w, 400, "PENDING");
            (await CellAsync(w.LocA)).Should().Be((70m, 80m), "đang chờ duyệt: số đang tính giữ nguyên, số nếu duyệt để riêng");

            // Đổi món đã duyệt sau công bố (chỉ phủ lên thực đơn): bước 3 phải theo món mới như bước 4 – 45.000 ₫ = 90 %; định lượng riêng của món cũ không còn tính.
            Guid other = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                var old = await db.Dish.FirstAsync(d => d.Id == w.Dish);
                db.Dish.Add(new Dish { Id = other, Code = "MOI1", Name = "Món đổi đã duyệt", DishCategoryId = old.DishCategoryId, StandardCost = 45000, Status = "Active" });
                db.MenuChangeRequest.Add(new MenuChangeRequest { Id = Guid.NewGuid(), RequestNo = "DM-T1", Reason = "Thiếu hàng", MenuId = w.Menu, MealDate = day, OriginalDishId = w.Dish, RequestedDishId = other, RequestStatus = "Approved", CreatedDate = day });
            });
            (await CellAsync(w.LocB)).Should().Be((90m, (decimal?)null), "món đã được duyệt đổi → bước 3 tính theo món mới");
            board = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={mon:yyyy-MM-dd}")).Ok().GetProperty("board");
            four = board.GetProperty("listCustomer").EnumerateArray().SelectMany(k => k.GetProperty("listPoint").EnumerateArray()).ToDictionary(p => p.GetProperty("deliveryLocationId").GetGuid(), p => p.GetProperty("fcPct").GetDecimal());
            four[w.LocB].Should().Be(90m, "bước 4 cùng số với bước 3");
            four[w.LocA].Should().Be((await CellAsync(w.LocA)).Fc!.Value);

            // Chi tiết điểm giao và phiếu gửi khách (cùng Order/GetWeek) phải ghi món mới, không ghi món đã bị đổi.
            var texts = (await c.GetResultAsync($"/api/Order/GetWeek?CustomerId={w.CustB}&DeliveryLocationId={w.LocB}&WeekStart={mon:yyyy-MM-dd}")).Ok().GetProperty("listRow").EnumerateArray()
                .Where(r => r.GetProperty("mealType").GetString() == "TRUA").Select(r => r.GetProperty("listCell")[(day - mon).Days].GetProperty("dishText").GetString()).ToList();
            texts.Should().NotBeEmpty().And.OnlyContain(t => t == "Món đổi đã duyệt", "dòng đơn cũ và hàng mặc định đều theo món đã duyệt đổi");
        }

        private static DateTime DlmMonday(DlmWorld.World w) => w.F.Clock.FixedNow!.Value.Date;

        [Fact]
        public async Task Customer_menu_prints_the_approved_size_for_that_customer_only()
        {
            var w = await DlmWorld.SeedAsync();
            await DlmWorld.RequestAsync(w, 350);
            using var c = w.F.CreateAuthorizedClient();
            async Task<List<string>> Weights(Guid customer)
            {
                var res = await c.GetAsync($"/api/Menu/ExportForCustomer?id={w.Menu}&customerId={customer}");
                res.IsSuccessStatusCode.Should().BeTrue();
                using var wb = new XLWorkbook(new MemoryStream(await res.Content.ReadAsByteArrayAsync()));
                return [.. wb.Worksheet(1).CellsUsed().Select(x => x.GetString()).Where(v => v.EndsWith(" g"))];
            }
            // Yêu cầu ngày 05/06 (thứ Ba) → chỉ ô thứ Ba của khách A là 350 g; 6 ngày còn lại theo chuẩn công thức 300 g.
            var a = await Weights(w.CustA);
            a.Count(v => v == "350 g").Should().Be(1);
            a.Count(v => v == "300 g").Should().Be(6);
            (await Weights(w.CustB)).Should().OnlyContain(v => v == "300 g");
        }

        [Fact]
        public async Task Customer_week_message_lists_only_approved_portions()
        {
            var w = await DlmWorld.SeedAsync();
            await DlmWorld.RequestAsync(w, 350);
            await DlmWorld.RequestAsync(w, 400, status: "PENDING", day: new DateTime(2035, 6, 6));
            string? text = await w.F.QueryAsync(db => Services.Implement.OrderService.SpecialPortionTextAsync(db, w.LocA, new DateTime(2035, 6, 4)));
            text.Should().StartWith("Định lượng riêng: Cá kho ").And.EndWith(" 350 g (T3)");
            (await w.F.QueryAsync(db => Services.Implement.OrderService.SpecialPortionTextAsync(db, w.LocB, new DateTime(2035, 6, 4)))).Should().BeNull();
        }
    }
}

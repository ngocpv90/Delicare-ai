using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Menu.MktTestSeed;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MKT-2 (D-227 a – i): đổi menu cả khách – Xem trước khớp Áp dụng (AC 1), tổng suất / thành tiền / Đã xác nhận không đổi (AC 4), ghi đè + hoàn tác,
    /// hoàn tác bị từ chối khi có người sửa tiếp (AC 5), máy chủ chặn đúng ô (AC 6), bấm hai lần không cộng trùng, một việc nhắc cho một khách.
    /// </summary>
    public class MktChangeMenuTests
    {
        private static object Body(Seed s, Guid set, string mode = "ALL", bool overwrite = false, int days = 5, object[]? parts = null, Guid[]? locs = null)
            => new
            {
                customerId = s.Customer, weekStart = Monday, mealType = "TRUA", mode, overwrite,
                listDay = Enumerable.Range(0, days).Select(i => new { mealDate = Monday.AddDays(i), setId = (Guid?)set, toDefault = false }).ToArray(),
                listPart = parts ?? [], listLocationId = locs ?? [],
            };

        private static List<JsonElement> Cells(JsonElement m) => m.GetProperty("listCell").EnumerateArray().ToList();

        private static Task<List<Order>> OrdersAsync(Seed s) => s.F.QueryAsync(db => db.Order.AsNoTracking().Where(o => o.CustomerId == s.Customer && !o.IsDeleted).ToListAsync());

        /// <summary>4 điểm × T2 – T6 có 100 suất Trưa (điểm 4 Đã xác nhận, điểm 3 có menu riêng C 30 ngày T4); điểm 5 khách mới chưa có số.</summary>
        private static async Task<HttpClient> FiveDaysAsync(Seed s)
        {
            var c = s.F.CreateAuthorizedClient();
            for (int p = 0; p < 4; p++)
            {
                var cells = Enumerable.Range(0, 5).Select(i => new { mealDate = Monday.AddDays(i), contractMealId = s.MealTrua, menuOptionNo = 1, quantity = 100m }).ToArray();
                (await PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = s.Loc[p], weekStart = Monday, confirm = p == 3, listCell = cells })).Ok();
            }
            (await AddSet(c, s, s.Loc[2], s.SetC, 30, Monday.AddDays(2))).Ok();
            return c;
        }

        [Fact]
        public async Task Preview_matches_apply_keeps_totals_and_confirmed_and_second_click_changes_nothing()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = await FiveDaysAsync(s);
                var before = await OrdersAsync(s);

                // Gọi không có ngày: ngày (menu mặc định), điểm giao, menu chọn được (FC theo giá khách).
                var meta = (await PostJson(c, "/api/Order/PreviewChangeMenu", new { customerId = s.Customer, weekStart = Monday, mealType = "TRUA" })).Ok();
                meta.GetProperty("listDay").GetArrayLength().Should().Be(7);
                meta.GetProperty("listPoint").EnumerateArray().Single(p => p.GetProperty("deliveryLocationId").GetGuid() == s.Loc[4]).GetProperty("reason").GetString().Should().Contain("Khách mới");
                meta.GetProperty("listPoint").EnumerateArray().Single(p => p.GetProperty("deliveryLocationId").GetGuid() == s.Loc[2]).GetProperty("hasOwn").GetBoolean().Should().BeTrue();
                meta.GetProperty("listSet").EnumerateArray().Single(x => x.GetProperty("setId").GetGuid() == s.SetB).GetProperty("over").GetBoolean().Should().BeTrue("B 30.000 / 40.000 = 75 %");

                // AC 1: khách 5 điểm, đổi Trưa 5 ngày trong một lần – Xem trước khớp Áp dụng.
                var pv = (await PostJson(c, "/api/Order/PreviewChangeMenu", Body(s, s.SetB))).Ok();
                pv.GetProperty("changeCount").GetInt32().Should().Be(19, "4 điểm × 5 ngày − ô có menu riêng");
                pv.GetProperty("skipCount").GetInt32().Should().Be(6, "điểm 3 T4 menu riêng + khách mới 5 ngày");
                Cells(pv).Single(x => x.GetProperty("deliveryLocationId").GetGuid() == s.Loc[2] && x.GetProperty("mealDate").GetDateTime() == Monday.AddDays(2))
                    .GetProperty("reason").GetString().Should().Be("Đã có menu riêng, giữ nguyên");
                pv.GetProperty("listWarning").EnumerateArray().Select(x => x.GetString()).Should().Contain(w => w!.Contains("FC vượt")).And.Contain(w => w!.Contains("1 điểm khách đã xác nhận"));
                (await OrdersAsync(s)).Sum(o => o.TotalQuantity).Should().Be(before.Sum(o => o.TotalQuantity), "Xem trước không ghi");

                var ap = await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, s.SetB));
                var applied = ap.Ok();
                applied.GetProperty("appliedCount").GetInt32().Should().Be(19);
                applied.GetProperty("skipCount").GetInt32().Should().Be(6);
                Cells(applied).Where(x => x.GetProperty("ok").GetBoolean()).Should().OnlyContain(x => x.GetProperty("applied").GetBoolean());
                applied.GetProperty("batchId").GetGuid().Should().NotBeEmpty();

                // AC 4: tổng suất, thành tiền, Đã xác nhận không đổi.
                var after = await OrdersAsync(s);
                foreach (var o in before)
                {
                    var a = after.Single(x => x.Id == o.Id);
                    (a.TotalQuantity, a.TotalAmount, a.Status).Should().Be((o.TotalQuantity, o.TotalAmount, o.Status));
                }
                after.Single(o => o.DeliveryLocationId == s.Loc[3] && o.MealDate == Monday).Status.Should().Be("Confirmed");
                var l0 = await LinesAsync(s, s.Loc[0]);
                (l0.Qty(1), l0.Qty(2)).Should().Be((0m, 100m));
                var l2wed = await LinesAsync(s, s.Loc[2], Monday.AddDays(2));
                l2wed.Sum(l => l.Quantity).Should().Be(100);
                l2wed.Should().Contain(l => l.Quantity == 30 && l.MenuOptionNo > 1, "menu riêng C giữ nguyên");
                // Hai điểm cùng menu B cùng ngày → một lựa chọn (không tạo hai lựa chọn cùng menu).
                (await s.F.QueryAsync(db => db.MenuLine.Where(l => l.MenuId == s.Week && !l.IsDeleted && l.DayOfWeek == 1 && l.SourceMenuId == s.SetB).Select(l => l.SequenceNo).Distinct().CountAsync())).Should().Be(1);

                // Bấm hai lần: không cộng trùng.
                (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, s.SetB))).Fail("Không có ô nào đổi được");
                (await OrdersAsync(s)).Sum(o => o.TotalQuantity).Should().Be(before.Sum(o => o.TotalQuantity));

                // Lịch sử đơn từng điểm + một việc nhắc Kinh doanh cho khách (điểm 4 đã xác nhận).
                var orderMon = after.Single(o => o.DeliveryLocationId == s.Loc[0] && o.MealDate == Monday).Id;
                (await s.F.QueryAsync(db => db.AuditChange.CountAsync(a => a.IdChange == orderMon && a.Action == OrderService.MenuChangeEntity))).Should().Be(1);
                var board = (await c.GetResultAsync("/api/MyTask/GetMine")).Ok();
                board.GetProperty("listTask").EnumerateArray().Where(t => t.GetProperty("kind").GetString() == "MENU_CHANGE_NOTIFY" && t.GetProperty("customerId").GetString() == s.Customer.ToString())
                    .Should().ContainSingle().Which.GetProperty("title").GetString().Should().Contain("đã đổi menu 19 ô");

                // Dải Hoàn tác.
                var last = (await c.GetResultAsync($"/api/Order/GetChangeMenuLast?weekStart={Monday:yyyy-MM-dd}&customerId={s.Customer}")).ListData.EnumerateArray().Single();
                last.GetProperty("cellCount").GetInt32().Should().Be(19);
            }
        }

        [Fact]
        public async Task Overwrite_then_undo_restores_own_menu_and_undo_refused_after_someone_edits()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = await FiveDaysAsync(s);
                var ap = (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, s.SetB, overwrite: true))).Ok();
                ap.GetProperty("appliedCount").GetInt32().Should().Be(20, "ghi đè cả ô có menu riêng");
                var wed = await LinesAsync(s, s.Loc[2], Monday.AddDays(2));
                wed.Should().ContainSingle(l => l.Quantity > 0).Which.Quantity.Should().Be(100);

                var undo = await LegacyResult.ReadAsync(await c.PostAsync("/api/Order/UndoChangeMenu", new FormUrlEncodedContent([new("batchId", ap.GetProperty("batchId").GetGuid().ToString())])));
                undo.Ok();
                wed = await LinesAsync(s, s.Loc[2], Monday.AddDays(2));
                wed.Qty(1).Should().Be(70);
                wed.Where(l => l.MenuOptionNo > 1).Should().ContainSingle(l => l.Quantity == 30, "về đúng menu riêng C 30 như trước");
                (await LinesAsync(s, s.Loc[0])).Qty(1).Should().Be(100);
                (await c.GetResultAsync($"/api/Order/GetChangeMenuLast?weekStart={Monday:yyyy-MM-dd}&customerId={s.Customer}")).ListData.GetArrayLength().Should().Be(0);

                // Đổi lại, rồi có người sửa tiếp một ô → hoàn tác bị từ chối, nói rõ ô nào.
                var ap2 = (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, s.SetB))).Ok();
                (await SaveTotals(c, s, s.Loc[1], 110, Monday.AddDays(1))).Ok();
                var refused = await LegacyResult.ReadAsync(await c.PostAsync("/api/Order/UndoChangeMenu", new FormUrlEncodedContent([new("batchId", ap2.GetProperty("batchId").GetGuid().ToString())])));
                refused.Fail("đã sửa tiếp");
                refused.Message.Should().Contain("Xưởng 2 T3");
                (await LinesAsync(s, s.Loc[0])).Qty(1).Should().Be(0, "từ chối thì không đổi gì");
            }
        }

        [Fact]
        public async Task Server_blocks_exact_cells_cutoff_noserve_nodish_max_menus_and_nine_options()
        {
            Guid[] fake = [.. Enumerable.Range(0, 8).Select(_ => Guid.NewGuid())];
            var s = await SeedAsync(f => f.Settings["BusinessRules:Menu:MaxSetsPerMeal"] = "1", points: 2);
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                for (int i = 0; i < 6; i++)
                {
                    (await SaveDefault(c, s, s.LocA, 100, Monday.AddDays(i))).Ok();
                }
                await s.F.SeedAsync(async db =>
                {
                    // T7: Không phục vụ Trưa · T6: chưa có món · T3: đã có 9 lựa chọn (mặc định + 8).
                    var week = await db.Menu.SingleAsync(m => m.Id == s.Week);
                    week.Note = "[Không phục vụ] 6TRUA";
                    foreach (var l in db.MenuLine.Where(l => l.MenuId == s.Week && l.DayOfWeek == 5))
                    {
                        l.IsDeleted = true;
                    }
                    for (int i = 0; i < 8; i++)
                    {
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = s.Week, DishId = s.DishD, MealType = "TRUA", SequenceNo = 2 + i, DayOfWeek = 2, SortOrder = 0, PortionQty = 1, SourceMenuId = fake[i] });
                    }
                });
                s.F.Clock.FixedNow = Monday.AddDays(-1).AddHours(21); // quá 20:00 CN → T2 đã chốt
                var pv = (await PostJson(c, "/api/Order/PreviewChangeMenu", Body(s, s.SetB, days: 6, locs: [s.LocA]))).Ok();
                string Why(int day) => Cells(pv).Single(x => x.GetProperty("mealDate").GetDateTime() == Monday.AddDays(day)).GetProperty("reason").GetString() ?? "";
                Why(0).Should().Contain("Đã chốt").And.Contain("Đổi món");
                Why(1).Should().Contain("9");
                Why(4).Should().Be("Chưa có món");
                Why(5).Should().Be("Không phục vụ");
                Why(2).Should().BeEmpty();
                var part = (await PostJson(c, "/api/Order/PreviewChangeMenu", Body(s, s.SetB, mode: "PART", days: 4, locs: [s.LocA], parts: [new { deliveryLocationId = s.LocA, quantity = 30 }]))).Ok();
                Cells(part).Single(x => x.GetProperty("mealDate").GetDateTime() == Monday.AddDays(2)).GetProperty("reason").GetString().Should().Contain("tối đa 1");

                // Gọi thẳng API Áp dụng: chỉ ô hợp lệ (T4, T5) được ghi.
                var ap = (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, s.SetB, days: 6, locs: [s.LocA]))).Ok();
                ap.GetProperty("appliedCount").GetInt32().Should().Be(2);
                (await LinesAsync(s, s.LocA, Monday)).Qty(1).Should().Be(100, "ngày đã chốt không đổi");
                (await LinesAsync(s, s.LocA, Monday.AddDays(2))).Qty(1).Should().Be(0);
            }
        }

        [Fact]
        public async Task Partial_change_keeps_total_and_later_increase_goes_to_default()
        {
            var s = await SeedAsync(points: 1);
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                (await SaveDefault(c, s, s.LocA, 100)).Ok();
                (await PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, s.SetB, mode: "PART", days: 1, parts: [new { deliveryLocationId = s.LocA, quantity = 30 }]))).Ok();
                var l = await LinesAsync(s, s.LocA);
                (l.Qty(1), l.Where(x => x.MenuOptionNo > 1).Sum(x => x.Quantity)).Should().Be((70m, 30m));
                // AC 3: tăng lên 120 → menu thêm 30, mặc định 90.
                (await SaveTotals(c, s, s.LocA, 120)).Ok();
                l = await LinesAsync(s, s.LocA);
                (l.Qty(1), l.Where(x => x.MenuOptionNo > 1).Sum(x => x.Quantity)).Should().Be((90m, 30m));
            }
        }

        [Fact]
        public async Task Two_users_apply_at_once_one_wins_no_double_option()
        {
            var s = await SeedAsync(points: 2);
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                (await SaveDefault(c, s, s.LocA, 100)).Ok();
                (await SaveDefault(c, s, s.LocB, 50)).Ok();
                using var c2 = s.F.CreateAuthorizedClient();
                var r = await Task.WhenAll(PostJson(c, "/api/Order/ApplyChangeMenu", Body(s, s.SetB, days: 1)), PostJson(c2, "/api/Order/ApplyChangeMenu", Body(s, s.SetB, days: 1)));
                r.Count(x => x.Code == 200).Should().Be(1);
                r.Count(x => x.Code == 400).Should().Be(1);
                (await LinesAsync(s, s.LocA)).Sum(l => l.Quantity).Should().Be(100);
                (await LinesAsync(s, s.LocB)).Sum(l => l.Quantity).Should().Be(50);
                (await s.F.QueryAsync(db => db.MenuLine.Where(l => l.MenuId == s.Week && !l.IsDeleted && l.DayOfWeek == 1 && l.SourceMenuId == s.SetB).Select(l => l.SequenceNo).Distinct().CountAsync())).Should().Be(1);
            }
        }

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, bool edit)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = "mkt-" + user.ToString("N")[..8], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Code = "MKT" + group.ToString("N")[..6], Name = "Nhóm MKT " + group.ToString("N")[..4] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == "#/crm-order");
                if (m == null)
                {
                    m = new ObjectMenu { Id = Guid.NewGuid(), Name = "Đơn hàng theo ngày", MetaLink = "#/crm-order", IsActive = true, LevelShow = 2 };
                    db.ObjectMenu.Add(m);
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = m.Id, AllowAccess = true, AllowEdit = edit });
            });
            return user;
        }

        [Fact]
        public async Task Permission_same_as_SaveWeekSet_edit_changes_view_only_blocked()
        {
            var s = await SeedAsync(points: 1);
            using (s.F)
            {
                using var admin = s.F.CreateAuthorizedClient();
                (await SaveDefault(admin, s, s.LocA, 100)).Ok();
                using var view = s.F.CreateAuthorizedClient(await UserAsync(s.F, edit: false));
                (await view.PostAsJsonAsync("/api/Order/ApplyChangeMenu", Body(s, s.SetB, days: 1))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
                (await view.PostAsJsonAsync("/api/Order/PreviewChangeMenu", Body(s, s.SetB, days: 1))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
                (await view.GetResultAsync($"/api/Order/GetChangeMenuLast?weekStart={Monday:yyyy-MM-dd}")).Ok();
                using var none = s.F.CreateAuthorizedClient(Guid.NewGuid());
                (await none.GetAsync($"/api/Order/GetChangeMenuLast?weekStart={Monday:yyyy-MM-dd}")).StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized);
                using var sales = s.F.CreateAuthorizedClient(await UserAsync(s.F, edit: true));
                (await PostJson(sales, "/api/Order/ApplyChangeMenu", Body(s, s.SetB, days: 1))).Ok().GetProperty("appliedCount").GetInt32().Should().Be(1);
            }
        }
    }
}

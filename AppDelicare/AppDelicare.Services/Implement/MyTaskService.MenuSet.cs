using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>MENU-SET-1 (D-207 b): việc "Menu vượt trần" – giá NCC đổi / khóa công thức mới làm menu Đang dùng vượt trần (hệ thống gắn Vượt trần, thôi gợi ý).</summary>
    public partial class MyTaskService
    {
        public const string SourceMenuSet = "MENU_SET";
        public const string MenuSetScreenId = "menu-set";

        /// <summary>Menu do tôi lập (chưa ai lập → mọi người có quyền Sửa thấy) đang Vượt trần → 1 việc gộp.</summary>
        private async Task MenuSetOverCapAsync(MyTaskBoardModel board, Guid me)
        {
            var db = unitOfWork.DbContext;
            var over = await db.Menu.AsNoTracking()
                .Where(m => !m.IsDeleted && m.MenuType == MenuSetRules.Type && m.Status == MenuSetRules.OverCap)
                .Select(m => new { m.Id, m.Code, m.Name, m.CreatedBy }).ToListAsync();
            var mine = over.Where(m => m.CreatedBy == me).ToList();
            if (mine.Count == 0)
            {
                // Menu gom từ thực đơn cũ (người lập = system) → giao cho mọi người có quyền Sửa.
                var system = await db.User.AsNoTracking().Where(u => u.UserName == "system").Select(u => (Guid?)u.Id).FirstOrDefaultAsync();
                mine = over.Where(m => m.CreatedBy == null || m.CreatedBy == system).ToList();
            }
            if (mine.Count == 0)
            {
                return;
            }
            var t = New(SourceMenuSet, "MENU_SET_OVER_CAP", $"{mine.Count} menu vượt trần giá – đổi món rẻ hơn hoặc bỏ bữa", MyTaskUrgency.High);
            t.Description = string.Join(" · ", mine.OrderBy(m => m.Code).Take(5).Select(m => $"{m.Code} {m.Name}")) + (mine.Count > 5 ? $" … (+{mine.Count - 5})" : string.Empty);
            t.ObjectType = "MENU_SET";
            t.ActionCode = "OPEN"; t.ActionLabel = "Mở danh sách menu"; t.CanAct = true;
            t.Link = $"#/{MenuSetScreenId}?over=1";
            board.ListTask.Add(t);
        }

        /// <summary>
        /// MKT-2 (D-227 g): đổi menu cả khách ở điểm khách đã xác nhận → MỘT việc cho MỘT khách "Báo lại khách … đã đổi menu" (gộp mọi lần đổi, mọi ô).
        /// Hết việc khi gửi lại bảng tuần cho các điểm đó (nhật ký Gửi khách sau lần đổi), hoàn tác, hoặc tuần đã qua. Việc của người phụ trách khách
        /// (khách chưa giao → người đổi).
        /// </summary>
        private async Task MenuChangeNotifyAsync(MyTaskBoardModel board, Guid me)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today;
            var batches = (await OrderService.MenuChangeBatchesAsync(db, clock.Now.AddDays(-14)))
                .Where(b => b.Batch.Confirmed.Count > 0 && b.Batch.WeekStart.AddDays(6) >= today).ToList();
            if (batches.Count == 0)
            {
                return;
            }
            var cusIds = batches.Select(b => b.Batch.CustomerId).Distinct().ToList();
            var owners = await db.Customer.AsNoTracking().Where(c => cusIds.Contains(c.Id)).Select(c => new { c.Id, c.UserAssignId }).ToDictionaryAsync(c => c.Id, c => c.UserAssignId);
            var locs = batches.SelectMany(b => b.Batch.Confirmed).Distinct().ToList();
            var sent = await OrderWeekLog.StateAsync(db, locs, batches.Min(b => b.Batch.WeekStart), [OrderWeekLog.Sent]);
            foreach (var g in batches.GroupBy(b => b.Batch.CustomerId))
            {
                Guid? owner = owners.GetValueOrDefault(g.Key);
                if (!(owner == me || (owner == null && g.Any(b => b.By == me))))
                {
                    continue;
                }
                // Còn điểm đã xác nhận chưa được gửi lại sau lần đổi.
                var open = g.Where(b => b.Batch.Confirmed.Any(l => !(sent.TryGetValue(l, out var s) && s.Monday == b.Batch.WeekStart.Date && s.At >= b.At))).ToList();
                if (open.Count == 0)
                {
                    continue;
                }
                var last = open.OrderByDescending(b => b.At).First();
                int cells = open.Sum(b => b.Batch.Cells.Count);
                var t = New(SourceSales, "MENU_CHANGE_NOTIFY", $"Báo lại khách {last.Batch.CustomerName}: đã đổi menu {cells} ô", MyTaskUrgency.High);
                t.Description = string.Join(" · ", open.Select(b => $"{MenuService.MealName(b.Batch.MealType)} tuần {b.Batch.WeekStart:dd/MM}").Distinct())
                    + $" · {open.SelectMany(b => b.Batch.Confirmed).Distinct().Count()} điểm đã xác nhận – gửi lại bảng tuần cho khách";
                t.CustomerId = g.Key;
                t.CustomerName = last.Batch.CustomerName;
                t.DueAt = orderService.CutoffOf(last.Batch.WeekStart);
                t.ObjectType = "ORDER_WEEK";
                t.ActionCode = "OPEN"; t.ActionLabel = "Mở Đăng ký suất tuần"; t.CanAct = true;
                t.Link = $"#/crm-order-week?week={last.Batch.WeekStart:yyyy-MM-dd}";
                board.ListTask.Add(t);
            }
        }

        /// <summary>MENU-SET-2 (D-207 d): thực đơn chung tuần Nháp bị COO trả lại (dấu "[Trả lại …]" gần nhất) → "Sửa thực đơn tuần dd/MM bị trả lại" + lý do.</summary>
        private async Task MenuWeekReturnedAsync(MyTaskBoardModel board)
        {
            DateTime today = clock.Today;
            var weeks = await unitOfWork.DbContext.Menu.AsNoTracking()
                .Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.Status == MenuStatus.Draft && m.EffectiveFrom != null && m.EffectiveFrom > today.AddDays(-7)
                    && m.Note != null && m.Note.Contains(MenuService.ReturnMark))
                .ToListAsync();
            foreach (var menu in weeks.Where(m => MenuService.WeekStateOf(m) == MenuService.StateReturned).OrderBy(m => m.EffectiveFrom))
            {
                DateTime monday = OrderService.MondayOf(menu.EffectiveFrom!.Value);
                var ret = MenuService.ParseMarks(menu.Note).Last(x => x.Mark == MenuService.ReturnMark);
                var t = New(SourceMenuSet, "MENU_WEEK_RETURNED", $"Sửa thực đơn tuần {monday:dd/MM} – COO trả lại", MyTaskUrgency.High);
                t.Description = string.Join(" · ", new[] { ret.Text is { } r ? "Lý do: " + r : null, ret.By, ret.At is { } at ? at.ToString("HH:mm dd/MM") : null }.Where(s => s != null));
                // KHT-FIX-1.3 (D-228 u): bật Kế hoạch tuần → cùng hạn bước 1 (hết ngày Thứ Tư); tắt → giữ hạn cũ (thứ Năm 00:00).
                t.DueAt = WeekPlanRules.On(prepRules.Value) ? WeekPlanRules.MenuDueAt(monday) : monday.AddDays(-4);
                t.ObjectType = "MENU"; t.ObjectId = menu.Id; t.ObjectNo = menu.Code;
                t.ActionCode = "OPEN"; t.ActionLabel = "Sửa & gửi lại"; t.CanAct = true;
                t.Link = $"#/{MenuWeekScreenId}?week={monday:yyyy-MM-dd}";
                board.ListTask.Add(t);
            }
        }
    }
}

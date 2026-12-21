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
                t.DueAt = monday.AddDays(-4);
                t.ObjectType = "MENU"; t.ObjectId = menu.Id; t.ObjectNo = menu.Code;
                t.ActionCode = "OPEN"; t.ActionLabel = "Sửa & gửi lại"; t.CanAct = true;
                t.Link = $"#/{MenuWeekScreenId}?week={monday:yyyy-MM-dd}";
                board.ListTask.Add(t);
            }
        }
    }
}
